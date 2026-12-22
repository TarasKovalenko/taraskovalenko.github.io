using Microsoft.Extensions.AI;

using Xunit;

namespace MiniHarness.Tests;

public sealed class HarnessTests : IDisposable
{
    private readonly string _workspace = Directory.CreateTempSubdirectory("harness-").FullName;

    public HarnessTests()
    {
        Directory.CreateDirectory(Path.Combine(_workspace, "src"));
        File.WriteAllText(Path.Combine(_workspace, "src", "BonusCalculator.cs"), "class Bonus\n{\n    decimal P(decimal x) => Math.Round(x / 10m);\n}\n");
        File.WriteAllText(Path.Combine(_workspace, "README.md"), "# Test shop\n");
    }

    public void Dispose() => Directory.Delete(_workspace, recursive: true);

    private AIFunction[] Tools()
    {
        var files = new WorkspaceTools(_workspace);
        return
        [
            AIFunctionFactory.Create(files.ListFiles, "list_files"),
            AIFunctionFactory.Create(files.ReadFile, "read_file"),
        ];
    }

    [Fact]
    public async Task ScriptedRunListsReadsAndAnswersInThreeSteps()
    {
        var log = new StringWriter();
        var harness = new Harness(new ScriptedModel(), Tools(), maxSteps: 10, log);

        var result = await harness.RunAsync("system", "why 2.5 -> 2?", TestContext.Current.CancellationToken);

        Assert.Equal(3, result.Steps);
        Assert.False(result.StoppedByLimit);
        Assert.Contains("src/BonusCalculator.cs, line 3", result.Answer, StringComparison.Ordinal);
        Assert.Contains("model asks: list_files()", log.ToString(), StringComparison.Ordinal);
        Assert.Contains("model asks: read_file(path: src/BonusCalculator.cs)", log.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task StopsAtTheStepLimitWhenTheModelNeverAnswers()
    {
        var harness = new Harness(new AlwaysCalls("list_files", []), Tools(), maxSteps: 3, TextWriter.Null);

        var result = await harness.RunAsync("system", "task", TestContext.Current.CancellationToken);

        Assert.True(result.StoppedByLimit);
        Assert.Equal(3, result.Steps);
    }

    [Fact]
    public async Task ReadingOutsideTheWorkspaceReturnsAnErrorToTheModel()
    {
        var model = new AlwaysCalls("read_file", new() { ["path"] = "../../etc/passwd" });
        var harness = new Harness(model, Tools(), maxSteps: 2, TextWriter.Null);

        await harness.RunAsync("system", "task", TestContext.Current.CancellationToken);

        var result = Assert.Single(model.SeenResults.Distinct());
        Assert.StartsWith("Error:", result, StringComparison.Ordinal);
        Assert.Contains("outside the project", result, StringComparison.Ordinal);
    }

    [Fact]
    public async Task UnknownToolReturnsAnErrorInsteadOfCrashing()
    {
        var model = new AlwaysCalls("delete_database", []);
        var harness = new Harness(model, Tools(), maxSteps: 2, TextWriter.Null);

        await harness.RunAsync("system", "task", TestContext.Current.CancellationToken);

        Assert.Contains("Error: there is no tool called delete_database.", model.SeenResults);
    }

    [Fact]
    public void WorkspaceToolsListFilesWithRelativePaths()
    {
        var listing = new WorkspaceTools(_workspace).ListFiles();

        Assert.Equal("README.md\nsrc/BonusCalculator.cs", listing);
    }

    /// <summary>A model that asks for the same tool forever and records what came back.</summary>
    private sealed class AlwaysCalls(string tool, Dictionary<string, object?> args) : IChatClient
    {
        public List<string> SeenResults { get; } = [];

        public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
        {
            SeenResults.AddRange(messages.SelectMany(m => m.Contents).OfType<FunctionResultContent>().Select(r => r.Result?.ToString() ?? string.Empty));
            var id = $"call_{SeenResults.Count + 1}";
            return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, [new FunctionCallContent(id, tool, args)])));
        }

        public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose()
        {
        }
    }
}
