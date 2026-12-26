using System.ComponentModel;

namespace SkillHarness;

internal sealed record Skill(string Name, string Description, string Folder);

/// <summary>Everything a harness needs for skills: a short list up front, the full text on request.</summary>
internal sealed class SkillCatalog
{
    private readonly Dictionary<string, Skill> _skills;

    public SkillCatalog(string root) =>
        _skills = Directory
            .EnumerateFiles(root, "SKILL.md", SearchOption.AllDirectories)
            .Select(Parse)
            .ToDictionary(s => s.Name, StringComparer.Ordinal);

    /// <summary>This goes into the system prompt on every request, so it has to be short.</summary>
    public string Listing() =>
        string.Join('\n', _skills.Values
            .OrderBy(s => s.Name, StringComparer.Ordinal)
            .Select(s => $"- {s.Name}: {s.Description}"));

    [Description("Loads the full instructions of a skill. Call it before you start a task that matches a skill.")]
    public string LoadSkill([Description("Skill name from the list.")] string name)
    {
        var lines = File.ReadAllLines(Path.Combine(Find(name).Folder, "SKILL.md"));
        return string.Join('\n', lines.Skip(1).SkipWhile(l => l != "---").Skip(1)).Trim();
    }

    [Description("Reads an extra file that the skill instructions mention.")]
    public string ReadSkillFile(string name, [Description("File name, for example money-rules.md.")] string file)
    {
        var folder = Find(name).Folder;
        var path = Path.GetFullPath(Path.Combine(folder, file));
        return path.StartsWith(folder + Path.DirectorySeparatorChar, StringComparison.Ordinal)
            ? File.ReadAllText(path)
            : throw new ArgumentException($"{file} is outside the skill.");
    }

    private Skill Find(string name) =>
        _skills.TryGetValue(name, out var skill) ? skill : throw new ArgumentException($"There is no skill called {name}.");

    // Reads only "key: value" lines. A real harness uses a YAML parser.
    private static Skill Parse(string file)
    {
        var fields = File.ReadLines(file)
            .Skip(1)
            .TakeWhile(l => l != "---")
            .Select(l => l.Split(": ", 2))
            .Where(p => p.Length == 2)
            .ToDictionary(p => p[0], p => p[1], StringComparer.Ordinal);

        return new Skill(fields["name"], fields["description"], Path.GetDirectoryName(Path.GetFullPath(file))!);
    }
}
