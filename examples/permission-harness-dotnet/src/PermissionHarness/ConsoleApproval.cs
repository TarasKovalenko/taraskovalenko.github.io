using Microsoft.Extensions.AI;

namespace PermissionHarness;

internal static class ConsoleApproval
{
    /// <summary>Shows the edit and waits. Anything except "y" means no, including closed input.</summary>
    public static bool Ask(FunctionCallContent call)
    {
        Console.WriteLine();
        Console.WriteLine($"  The model wants to edit {call.Arguments?["path"]}:");
        Print('-', call.Arguments?["oldText"]);
        Print('+', call.Arguments?["newText"]);
        Console.Write("  Allow? [y/N] ");
        var answer = Console.ReadLine();
        Console.WriteLine();
        return answer?.Trim().Equals("y", StringComparison.OrdinalIgnoreCase) == true;
    }

    private static void Print(char sign, object? text)
    {
        foreach (var line in (text?.ToString() ?? "").Split('\n'))
        {
            // Control characters could redraw the screen and hide what is being approved.
            Console.WriteLine($"  {sign} {string.Concat(line.Select(c => char.IsControl(c) ? '?' : c))}");
        }
    }
}
