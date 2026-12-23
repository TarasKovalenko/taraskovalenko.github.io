namespace PermissionHarness;

/// <summary>One folder the agent works in. Every path the model sends goes through <see cref="Relative"/>.</summary>
internal sealed class Workspace(string root)
{
    public string Root { get; } = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));

    /// <summary>Turns "src/../tests/X.cs" into "tests/X.cs", and refuses anything outside the folder.</summary>
    public string Relative(string path)
    {
        var full = Path.GetFullPath(Path.Combine(Root, path));
        if (!full.StartsWith(Root + Path.DirectorySeparatorChar, StringComparison.Ordinal))
        {
            throw new UnauthorizedAccessException($"{path} is outside the project.");
        }

        return Path.GetRelativePath(Root, full).Replace('\\', '/');
    }

    public string Full(string path) => Path.Combine(Root, Relative(path));

    /// <summary>Copies the sample into a temp folder, so the agent never edits the original.</summary>
    public static Workspace CopyToTemp(string source)
    {
        var target = Directory.CreateTempSubdirectory("coffee-shop-").FullName;
        foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(source, file);
            if (IsBuildOutput(relative))
            {
                continue;
            }

            var copy = Path.Combine(target, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
            File.Copy(file, copy);
        }

        return new Workspace(target);
    }

    public static bool IsBuildOutput(string relativePath) =>
        relativePath.Replace('\\', '/').Split('/').Any(part => part is "bin" or "obj" or ".git");
}
