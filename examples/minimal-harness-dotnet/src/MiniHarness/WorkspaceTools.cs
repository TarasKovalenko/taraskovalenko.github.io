using System.ComponentModel;

namespace MiniHarness;

/// <summary>
/// The only things the model can ask for. Both are read-only, and both stay inside one folder.
/// </summary>
internal sealed class WorkspaceTools(string root)
{
    private readonly string _root = Path.GetFullPath(root);

    [Description("Lists every file in the project, one relative path per line.")]
    public string ListFiles() =>
        string.Join('\n', Directory
            .EnumerateFiles(_root, "*", SearchOption.AllDirectories)
            .Select(f => Path.GetRelativePath(_root, f).Replace('\\', '/'))
            .Order(StringComparer.Ordinal));

    [Description("Reads one file from the project. Returns its lines with line numbers.")]
    public string ReadFile([Description("Relative path, as list_files returns it.")] string path)
    {
        var full = Path.GetFullPath(Path.Combine(_root, path));

        // The model picks the path. The harness decides whether it is allowed.
        if (!full.StartsWith(_root + Path.DirectorySeparatorChar, StringComparison.Ordinal))
        {
            throw new UnauthorizedAccessException($"{path} is outside the project.");
        }

        var lines = File.ReadAllLines(full);
        return string.Join('\n', lines.Select((line, i) => $"{i + 1}: {line}"));
    }
}
