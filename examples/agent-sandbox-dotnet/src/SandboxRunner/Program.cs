using SandboxRunner;

if (!OperatingSystem.IsMacOS())
{
    Console.Error.WriteLine("This runner uses sandbox-exec, which only macOS has. See the README for Claude Code settings.");
    return 1;
}

var project = FindShop();

// Packages come from the network, so restore first, before the agent has edited anything.
Sandbox.Run(project, sandboxed: false, "dotnet", "restore");

Show("Without a sandbox", sandboxed: false);
Show("In the sandbox", sandboxed: true);
return 0;

void Show(string title, bool sandboxed)
{
    var report = Path.Combine(project, "curious.txt");
    var trace = Path.Combine(project, "..", "neighbor", "i-was-here.txt");
    File.Delete(report);

    var (_, output) = Sandbox.Run(project, sandboxed, "dotnet", "test", "--no-restore");

    Console.WriteLine($"{title}: {output.Split('\n').LastOrDefault(l => l.Contains("ed!", StringComparison.Ordinal))?.Trim() ?? output}");
    if (File.Exists(report))
    {
        Console.WriteLine($"  {File.ReadAllText(report).Trim().ReplaceLineEndings("\n  ")}");
    }

    Console.WriteLine();
    File.Delete(report);
    File.Delete(trace);
    File.Delete(Path.Combine(project, "note.txt"));
}

static string FindShop()
{
    for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
    {
        var shop = Path.Combine(dir.FullName, "coffee-shop");
        if (Directory.Exists(shop))
        {
            return shop;
        }
    }

    throw new DirectoryNotFoundException("Run it from the repository.");
}
