using System.ComponentModel;

namespace PermissionHarness;

/// <summary>What the model can ask for. Whether it gets it is decided in <see cref="Policy"/>.</summary>
internal sealed class WorkspaceTools(Workspace workspace, TimeSpan commandTimeout)
{
    [Description("Lists every file in the project, one relative path per line.")]
    public string ListFiles() =>
        string.Join('\n', Directory
            .EnumerateFiles(workspace.Root, "*", SearchOption.AllDirectories)
            .Select(f => Path.GetRelativePath(workspace.Root, f).Replace('\\', '/'))
            .Where(f => !Workspace.IsBuildOutput(f))
            .Order(StringComparer.Ordinal));

    [Description("Reads one file from the project. Returns its lines with line numbers.")]
    public string ReadFile([Description("Relative path, as list_files returns it.")] string path)
    {
        var lines = File.ReadAllLines(workspace.Full(path));
        return string.Join('\n', lines.Select((line, i) => $"{i + 1}: {line}"));
    }

    [Description("Replaces one piece of text in an existing file. Read the file first.")]
    public string EditFile(
        [Description("Relative path, as list_files returns it.")] string path,
        [Description("Exact text to replace, without line numbers. Must occur exactly once in the file.")] string oldText,
        [Description("Text to put in its place.")] string newText)
    {
        var file = workspace.Full(path);
        var content = File.ReadAllText(file);

        var first = oldText.Length == 0 ? -1 : content.IndexOf(oldText, StringComparison.Ordinal);
        if (first < 0)
        {
            throw new ArgumentException($"old text not found in {path}. Read the file again.");
        }

        if (content.IndexOf(oldText, first + 1, StringComparison.Ordinal) >= 0)
        {
            throw new ArgumentException($"old text occurs more than once in {path}. Include more lines around it.");
        }

        File.WriteAllText(file, content[..first] + newText + content[(first + oldText.Length)..]);
        return $"Edited {path}.";
    }

    [Description("Runs one command in the project folder and returns its exit code and output. There is no shell, so no pipes and no &&.")]
    public Task<string> RunCommand(
        [Description("For example: dotnet test")] string command,
        CancellationToken ct) =>
        CommandRunner.RunAsync(command, workspace.Root, commandTimeout, ct);
}
