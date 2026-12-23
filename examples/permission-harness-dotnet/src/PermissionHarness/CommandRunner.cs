using System.ComponentModel;
using System.Diagnostics;

namespace PermissionHarness;

internal static class CommandRunner
{
    private const int MaxOutputChars = 4_000;

    // The child process gets these variables and nothing else. API keys stay with the harness.
    private static readonly string[] PassedVariables =
        ["PATH", "HOME", "TMPDIR", "DOTNET_ROOT", "USERPROFILE", "SystemRoot", "TEMP", "TMP", "APPDATA", "LOCALAPPDATA", "ProgramFiles"];

    public static async Task<string> RunAsync(string command, string folder, TimeSpan timeout, CancellationToken ct)
    {
        var parts = command.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0)
        {
            throw new ArgumentException("The command is empty.");
        }

        var start = new ProcessStartInfo(parts[0], parts[1..])
        {
            WorkingDirectory = folder,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = true,
            UseShellExecute = false,
        };
        start.Environment.Clear();
        foreach (var name in PassedVariables)
        {
            if (Environment.GetEnvironmentVariable(name) is { } value)
            {
                start.Environment[name] = value;
            }
        }

        // English output, and no build servers that outlive the command and keep its output open.
        start.Environment["DOTNET_CLI_UI_LANGUAGE"] = "en";
        start.Environment["DOTNET_NOLOGO"] = "1";
        start.Environment["MSBUILDDISABLENODEREUSE"] = "1";
        start.Environment["UseSharedCompilation"] = "false";

        using var process = Start(start);
        process.StandardInput.Close();

        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(timeout);
        try
        {
            var output = process.StandardOutput.ReadToEndAsync(limit.Token);
            var error = process.StandardError.ReadToEndAsync(limit.Token);
            await process.WaitForExitAsync(limit.Token).ConfigureAwait(false);
            var text = (await output.ConfigureAwait(false) + await error.ConfigureAwait(false)).Trim();
            return $"exit code {process.ExitCode}\n{Shorten(text)}";
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            ct.ThrowIfCancellationRequested();
            return $"Error: {command} did not finish in {timeout.TotalSeconds:0} seconds and was stopped.";
        }
    }

    private static Process Start(ProcessStartInfo start)
    {
        try
        {
            return Process.Start(start) ?? throw new IOException($"Could not start {start.FileName}.");
        }
        catch (Win32Exception ex)
        {
            throw new IOException($"Could not start {start.FileName}: {ex.Message}", ex);
        }
    }

    /// <summary>Keeps the end of long output: that is where build and test summaries are.</summary>
    private static string Shorten(string text) =>
        text.Length <= MaxOutputChars ? text : $"[cut {text.Length - MaxOutputChars} chars]\n{text[^MaxOutputChars..]}";
}
