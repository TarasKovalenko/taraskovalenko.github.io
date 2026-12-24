// PostToolUse: the file is already changed, so there is nothing to block. Just tidy it up.
using System.Diagnostics;
using System.Text.Json;

using var call = JsonDocument.Parse(Console.OpenStandardInput());
var path = call.RootElement.GetProperty("tool_input").GetProperty("file_path").GetString()!;
if (!path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
{
    return 0;
}

var root = Environment.GetEnvironmentVariable("CLAUDE_PROJECT_DIR")!;
using var format = Process.Start(new ProcessStartInfo("dotnet",
    ["format", "whitespace", "CoffeeShop.csproj", "--include", Path.GetRelativePath(root, path)])
{
    WorkingDirectory = root,
})!;
format.WaitForExit();
return format.ExitCode;
