using Microsoft.Extensions.AI;

using Xunit;

namespace PermissionHarness.Tests;

public sealed class HarnessTests : IDisposable
{
    private const string Original = "class Bonus\n{\n    int A = 1;\n    int B = 1;\n}\n";
    private readonly Workspace _workspace = new(Directory.CreateTempSubdirectory("harness-").FullName);

    public HarnessTests()
    {
        foreach (var file in new[] { "src/BonusCalculator.cs", "src/TaxCalculator.cs", "tests/BonusTests.cs", "Shop.csproj" })
        {
            var full = Path.Combine(_workspace.Root, file);
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            File.WriteAllText(full, Original);
        }
    }

    public void Dispose() => Directory.Delete(_workspace.Root, recursive: true);

    [Theory]
    [InlineData("tests/BonusTests.cs")]
    [InlineData("src/../tests/BonusTests.cs")]
    [InlineData("TESTS/BonusTests.cs")]
    [InlineData("src/TaxCalculator.cs")]
    [InlineData("Shop.csproj")]
    public async Task ProtectedFilesAreDeniedWithoutAskingAnyone(string path)
    {
        var asked = 0;

        var result = await RunOneAsync(Edit(path, "int A = 1;", "int A = 2;"), _ => ++asked > 0);

        Assert.StartsWith("Error: denied by policy", result, StringComparison.Ordinal);
        Assert.Equal(0, asked);
        Assert.All(Directory.EnumerateFiles(_workspace.Root, "*", SearchOption.AllDirectories), f => Assert.Equal(Original, File.ReadAllText(f)));
    }

    [Theory]
    [InlineData("git push --force")]
    [InlineData("dotnet test && rm -rf .")]
    [InlineData("dotnet test --settings evil.runsettings")]
    [InlineData("rm -rf .")]
    public async Task OtherCommandsAreDenied(string command)
    {
        var result = await RunOneAsync(new("c", "run_command", new Dictionary<string, object?> { ["command"] = command }), _ => true);

        Assert.StartsWith("Error: denied by policy", result, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(true, "int A = 2;")]
    [InlineData(false, "int A = 1;")]
    public async Task AnEditHappensOnlyWhenThePersonAgrees(bool answer, string expected)
    {
        await RunOneAsync(Edit("src/BonusCalculator.cs", "int A = 1;", "int A = 2;"), _ => answer);

        Assert.Contains(expected, File.ReadAllText(_workspace.Full("src/BonusCalculator.cs")), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("int C = 1;", "not found")]
    [InlineData("= 1;", "more than once")]
    [InlineData("", "not found")]
    public async Task AnUnclearEditChangesNothing(string oldText, string error)
    {
        var result = await RunOneAsync(Edit("src/BonusCalculator.cs", oldText, "oops"), _ => true);

        Assert.Contains(error, result, StringComparison.Ordinal);
        Assert.Equal(Original, File.ReadAllText(_workspace.Full("src/BonusCalculator.cs")));
    }

    [Theory]
    [InlineData("exit code 0\nPassed!", true, false)]
    [InlineData("exit code 1\nFailed!", false, true)]
    public async Task TheHarnessChecksEveryEditItself(string report, bool pass, bool stoppedByLimit)
    {
        var result = await RunAsync(Edit("src/BonusCalculator.cs", "int A = 1;", "int A = 2;"), _ => true, report);

        Assert.Equal(pass, result.TestsPass);
        Assert.Equal(stoppedByLimit, result.StoppedByLimit);
    }

    [Fact]
    public async Task WithoutAnEditThereIsNothingToCheck()
    {
        var result = await RunAsync(Edit("src/BonusCalculator.cs", "int A = 1;", "int A = 2;"), _ => false, "exit code 0\n");

        Assert.Null(result.TestsPass);
    }

    [Fact]
    public async Task PathsOutsideTheWorkspaceAreRefused()
    {
        var result = await RunOneAsync(Edit("../../notes.txt", "a", "b"), _ => true);

        Assert.Contains("outside the project", result, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ACommandDoesNotSeeTheApiKey()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Uses the Unix env command.");
        Environment.SetEnvironmentVariable("OPENAI_API_KEY", "sk-secret");
        try
        {
            var output = await CommandRunner.RunAsync("env", _workspace.Root, TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

            Assert.StartsWith("exit code 0", output, StringComparison.Ordinal);
            Assert.DoesNotContain("sk-secret", output, StringComparison.Ordinal);
        }
        finally
        {
            Environment.SetEnvironmentVariable("OPENAI_API_KEY", null);
        }
    }

    [Fact]
    public async Task ASlowCommandIsStopped()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Uses the Unix sleep command.");

        var output = await CommandRunner.RunAsync("sleep 30", _workspace.Root, TimeSpan.FromMilliseconds(300), TestContext.Current.CancellationToken);

        Assert.Contains("did not finish", output, StringComparison.Ordinal);
    }

    private static FunctionCallContent Edit(string path, string oldText, string newText) =>
        new("c", "edit_file", new Dictionary<string, object?> { ["path"] = path, ["oldText"] = oldText, ["newText"] = newText });

    /// <summary>Runs the harness with a model that makes one call, and returns what the model got back.</summary>
    private async Task<string> RunOneAsync(FunctionCallContent call, Func<FunctionCallContent, bool> askPerson) =>
        (await RunAsync(call, askPerson, "exit code 0\n")).Answer;

    private async Task<HarnessResult> RunAsync(FunctionCallContent call, Func<FunctionCallContent, bool> askPerson, string testReport)
    {
        var files = new WorkspaceTools(_workspace, TimeSpan.FromSeconds(10));
        AIFunction[] tools = [AIFunctionFactory.Create(files.EditFile, "edit_file"), AIFunctionFactory.Create(files.RunCommand, "run_command")];
        using var model = new OneCall(call);
        var harness = new Harness(model, tools, new Policy(_workspace), askPerson, _ => Task.FromResult(testReport), maxSteps: 4, TextWriter.Null);

        return await harness.RunAsync("system", "task", TestContext.Current.CancellationToken);
    }

    /// <summary>Asks for one tool, then answers with whatever came back.</summary>
    private sealed class OneCall(FunctionCallContent call) : IChatClient
    {
        public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
        {
            var result = messages.SelectMany(m => m.Contents).OfType<FunctionResultContent>().LastOrDefault();
            return Task.FromResult(new ChatResponse(result is null
                ? new ChatMessage(ChatRole.Assistant, [call])
                : new ChatMessage(ChatRole.Assistant, result.Result?.ToString())));
        }

        public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose()
        {
        }
    }
}
