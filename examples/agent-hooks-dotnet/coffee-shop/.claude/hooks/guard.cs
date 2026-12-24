// PreToolUse: looks at a tool call before it runs. Exit code 2 blocks it, stderr goes to the model.
using System.Text.Json;
using System.Text.RegularExpressions;

using var call = JsonDocument.Parse(Console.OpenStandardInput());
var input = call.RootElement.GetProperty("tool_input");

return call.RootElement.GetProperty("tool_name").GetString() switch
{
    "Edit" or "Write" => CheckFile(input.GetProperty("file_path").GetString()!),
    "Bash" => CheckCommand(input.GetProperty("command").GetString()!),
    _ => 0,
};

static int CheckFile(string path)
{
    var root = Environment.GetEnvironmentVariable("CLAUDE_PROJECT_DIR")!;
    var file = Path.GetRelativePath(root, path).Replace('\\', '/');

    if (file.StartsWith("tests/", StringComparison.OrdinalIgnoreCase))
    {
        return Block("tests are read-only, fix the code instead");
    }

    return file.Equals("src/TaxCalculator.cs", StringComparison.OrdinalIgnoreCase)
        ? Block("tax rounding is agreed with accounting")
        : 0;
}

static int CheckCommand(string command) =>
    Regex.IsMatch(command, @"\bgit\b.*\bpush\b.*(\s--force|\s-f\b)")
        ? Block("force push is not allowed here")
        : 0;

static int Block(string reason)
{
    Console.Error.WriteLine($"Blocked: {reason}.");
    return 2;
}
