using System.Diagnostics;

namespace MiniFactory;

public sealed record ShellResult(int ExitCode, string Output);

public static class Shell
{
    public static async Task<ShellResult> RunAsync(string folder, string? input, string program, params string[] args)
    {
        var start = new ProcessStartInfo(program, args)
        {
            WorkingDirectory = folder,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEndAsync();
        var errors = process.StandardError.ReadToEndAsync();
        await process.StandardInput.WriteAsync(input);
        process.StandardInput.Close();
        await process.WaitForExitAsync();

        return new(process.ExitCode, process.ExitCode == 0 ? await output : await output + await errors);
    }

    public static async Task<string> GitAsync(string folder, params string[] args)
    {
        var result = await RunAsync(folder, null, "git",
            ["-c", "user.name=mini-factory", "-c", "user.email=factory@example.com", .. args]);
        return result.ExitCode == 0
            ? result.Output
            : throw new InvalidOperationException($"git {string.Join(' ', args)}: {result.Output}");
    }
}
