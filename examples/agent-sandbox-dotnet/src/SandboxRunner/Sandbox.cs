using System.Diagnostics;
using System.Runtime.InteropServices;

namespace SandboxRunner;

/// <summary>Runs a command in a project folder, with or without the macOS sandbox around it.</summary>
internal static class Sandbox
{
    // The command gets these variables and nothing else. API keys stay with the harness.
    private static readonly string[] PassedVariables = ["PATH", "HOME", "TMPDIR", "DOTNET_ROOT"];

    public static (int ExitCode, string Output) Run(string project, bool sandboxed, string program, params string[] arguments)
    {
        var start = sandboxed
            ? new ProcessStartInfo("/usr/bin/sandbox-exec", [.. Profile(project), program, .. arguments])
            : new ProcessStartInfo(program, arguments);

        start.WorkingDirectory = project;
        start.RedirectStandardOutput = true;
        start.RedirectStandardError = true;
        start.Environment.Clear();
        foreach (var name in PassedVariables)
        {
            if (Environment.GetEnvironmentVariable(name) is { } value)
            {
                start.Environment[name] = value;
            }
        }

        // English output, and no build servers: one started outside the sandbox would stay outside it.
        start.Environment["DOTNET_CLI_UI_LANGUAGE"] = "en";
        start.Environment["DOTNET_NOLOGO"] = "1";
        start.Environment["MSBUILDDISABLENODEREUSE"] = "1";
        start.Environment["UseSharedCompilation"] = "false";

        // Telemetry keeps its id in the home folder. The sandbox hides it, and the dotnet command crashes.
        start.Environment["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1";

        // The build asks git for the commit id, and git settings are in the home folder too.
        start.Environment["EnableSourceControlManagerQueries"] = "false";

        using var process = Process.Start(start)!;
        var error = process.StandardError.ReadToEndAsync();
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        return (process.ExitCode, output + error.Result);
    }

    private static string[] Profile(string project)
    {
        // The sandbox compares real paths, and /tmp on a Mac is a link to /private/tmp.
        project = RealPath(project);
        return
        [
            "-f", Path.Combine(AppContext.BaseDirectory, "project.sb"),
            "-D", $"PROJECT={project}",
            "-D", $"PARENT={Path.GetDirectoryName(project)}",
            "-D", $"HOME={RealPath(Environment.GetEnvironmentVariable("HOME")!)}",
            "-D", $"TMP={RealPath(Path.GetTempPath())}",
            "-D", $"DOTNET={RealPath(Path.Combine(RuntimeEnvironment.GetRuntimeDirectory(), "../../.."))}",
        ];
    }

    private static string RealPath(string path)
    {
        var full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        return full.StartsWith("/var/", StringComparison.Ordinal) || full.StartsWith("/tmp", StringComparison.Ordinal)
            ? "/private" + full
            : full;
    }
}
