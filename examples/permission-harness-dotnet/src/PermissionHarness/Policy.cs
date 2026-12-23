using Microsoft.Extensions.AI;

namespace PermissionHarness;

internal enum Permission
{
    Allow,
    Ask,
    Deny,
}

internal sealed record Decision(Permission Permission, string Reason = "");

/// <summary>Plain code that decides before a tool runs. The model cannot talk it into anything.</summary>
internal sealed class Policy(Workspace workspace)
{
    private static readonly string[] AllowedCommands = ["dotnet build", "dotnet test"];

    public Decision Check(FunctionCallContent call) => call.Name switch
    {
        "list_files" or "read_file" => new(Permission.Allow),
        "edit_file" => CheckEdit(Argument(call, "path")),
        "run_command" => CheckCommand(Argument(call, "command")),
        _ => new(Permission.Deny, $"no rule for {call.Name}"),
    };

    private Decision CheckEdit(string path)
    {
        // Compare the resolved path, or "src/../tests/X.cs" walks around the rule.
        var file = workspace.Relative(path);

        if (file.StartsWith("tests/", StringComparison.OrdinalIgnoreCase))
        {
            return new(Permission.Deny, "tests are read-only, fix the code instead");
        }

        if (file.Equals("src/TaxCalculator.cs", StringComparison.OrdinalIgnoreCase))
        {
            return new(Permission.Deny, "tax rounding is agreed with accounting");
        }

        return file.StartsWith("src/", StringComparison.OrdinalIgnoreCase)
            ? new(Permission.Ask)
            : new(Permission.Deny, "only files in src/ can be edited");
    }

    private static Decision CheckCommand(string command) =>
        AllowedCommands.Contains(command, StringComparer.Ordinal)
            ? new(Permission.Allow)
            : new(Permission.Deny, $"allowed commands: {string.Join(", ", AllowedCommands)}");

    private static string Argument(FunctionCallContent call, string name) =>
        call.Arguments?.TryGetValue(name, out var value) == true ? value?.ToString() ?? "" : "";
}
