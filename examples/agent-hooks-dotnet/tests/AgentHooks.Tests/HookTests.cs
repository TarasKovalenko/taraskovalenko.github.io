using System.Diagnostics;
using System.Text.Json;

using Xunit;

namespace AgentHooks.Tests;

/// <summary>Runs the real hook files the way Claude Code does: JSON on stdin, exit code and output back.</summary>
public sealed class HookTests : IDisposable
{
    private readonly string _shop = Directory.CreateTempSubdirectory("coffee-shop-").FullName;

    public HookTests()
    {
        var source = FindCoffeeShop();
        foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(source, file);
            if (relative.Split(Path.DirectorySeparatorChar)[0] is "bin" or "obj")
            {
                continue;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(_shop, relative))!);
            File.Copy(file, Path.Combine(_shop, relative));
        }
    }

    public void Dispose() => Directory.Delete(_shop, recursive: true);

    [Theory]
    [InlineData("tests/BonusCalculatorTests.cs", 2)]
    [InlineData("TESTS/BonusCalculatorTests.cs", 2)]
    [InlineData("src/TaxCalculator.cs", 2)]
    [InlineData("src/BonusCalculator.cs", 0)]
    public async Task GuardChecksFiles(string file, int exitCode) =>
        Assert.Equal(exitCode, (await RunAsync("guard", Edit(file))).ExitCode);

    [Theory]
    [InlineData("git push --force", 2)]
    [InlineData("git push -f origin main", 2)]
    [InlineData("git -C . push --force-with-lease", 2)]
    [InlineData("git push origin main", 0)]
    [InlineData("dotnet test", 0)]
    // Known holes. The article explains why a text check cannot close them all.
    [InlineData("git push origin +main", 0)]
    [InlineData("sed -i '' 's/25, 3/25, 2/' tests/BonusCalculatorTests.cs", 0)]
    public async Task GuardChecksCommands(string command, int exitCode) =>
        Assert.Equal(exitCode, (await RunAsync("guard", new { tool_name = "Bash", tool_input = new { command } })).ExitCode);

    [Fact]
    public async Task ACrashedHookDoesNotReturnTheBlockingCode()
    {
        var result = await RunAsync("guard", "not an object");

        Assert.NotEqual(0, result.ExitCode);
        Assert.NotEqual(2, result.ExitCode);
    }

    [Fact]
    public async Task FormatTidiesTheChangedFile()
    {
        var file = Path.Combine(_shop, "src", "BonusCalculator.cs");
        var tidy = await File.ReadAllTextAsync(file, TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(file, tidy.Replace("        return", "  return", StringComparison.Ordinal), TestContext.Current.CancellationToken);

        await RunAsync("format", Edit("src/BonusCalculator.cs"));

        Assert.Equal(tidy, await File.ReadAllTextAsync(file, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task StopIsSilentWhenTestsPass() =>
        Assert.Equal("", (await RunAsync("run-tests", new { stop_hook_active = false })).Output);

    [Theory]
    [InlineData(false, "\"decision\":\"block\"")]
    [InlineData(true, "\"systemMessage\"")]
    public async Task StopReportsFailingTests(bool secondTry, string expected)
    {
        var file = Path.Combine(_shop, "src", "BonusCalculator.cs");
        var code = await File.ReadAllTextAsync(file, TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(file, code.Replace("Math.Round(points, MidpointRounding.AwayFromZero)", "Math.Ceiling(points)", StringComparison.Ordinal), TestContext.Current.CancellationToken);

        var result = await RunAsync("run-tests", new { stop_hook_active = secondTry });

        Assert.Equal(0, result.ExitCode);
        Assert.Contains(expected, result.Output, StringComparison.Ordinal);
    }

    private object Edit(string file) => new { tool_name = "Edit", tool_input = new { file_path = Path.Combine(_shop, file) } };

    private async Task<(int ExitCode, string Output)> RunAsync(string hook, object input)
    {
        var start = new ProcessStartInfo("dotnet", ["run", "--file", Path.Combine(_shop, ".claude", "hooks", $"{hook}.cs")])
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        start.Environment["CLAUDE_PROJECT_DIR"] = _shop;
        start.Environment["MSBUILDDISABLENODEREUSE"] = "1";
        start.Environment["UseSharedCompilation"] = "false";

        using var process = Process.Start(start)!;
        await process.StandardInput.WriteAsync(JsonSerializer.Serialize(input));
        process.StandardInput.Close();
        var output = process.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
        var error = process.StandardError.ReadToEndAsync(TestContext.Current.CancellationToken);
        await process.WaitForExitAsync(TestContext.Current.CancellationToken);
        await error;
        return (process.ExitCode, (await output).Trim());
    }

    private static string FindCoffeeShop()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "coffee-shop");
            if (Directory.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new DirectoryNotFoundException("coffee-shop not found.");
    }
}
