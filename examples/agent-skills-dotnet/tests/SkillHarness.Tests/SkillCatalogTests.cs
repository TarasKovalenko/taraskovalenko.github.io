using Xunit;

namespace SkillHarness.Tests;

public sealed class SkillCatalogTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("skills-").FullName;
    private readonly SkillCatalog _catalog;

    public SkillCatalogTests()
    {
        var folder = Directory.CreateDirectory(Path.Combine(_root, "brew-coffee")).FullName;
        File.WriteAllText(Path.Combine(folder, "SKILL.md"), "---\nname: brew-coffee\ndescription: Brews coffee. Use when it is morning.\n---\n\nGrind the beans first.\n");
        File.WriteAllText(Path.Combine(folder, "beans.md"), "Arabica only.");
        _catalog = new SkillCatalog(_root);
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void TheListingHasTheDescriptionButNotTheInstructions() =>
        Assert.Equal("- brew-coffee: Brews coffee. Use when it is morning.", _catalog.Listing());

    [Fact]
    public void LoadingReturnsTheInstructionsWithoutFrontmatter() =>
        Assert.Equal("Grind the beans first.", _catalog.LoadSkill("brew-coffee"));

    [Fact]
    public void ExtraFilesAreReadOnRequest() =>
        Assert.Equal("Arabica only.", _catalog.ReadSkillFile("brew-coffee", "beans.md"));

    [Theory]
    [InlineData("../../secret.txt")]
    [InlineData("../brew-coffee-2/SKILL.md")]
    public void FilesOutsideTheSkillAreRefused(string file) =>
        Assert.Throws<ArgumentException>(() => _catalog.ReadSkillFile("brew-coffee", file));

    [Fact]
    public void AnUnknownSkillIsAnError() =>
        Assert.Throws<ArgumentException>(() => _catalog.LoadSkill("brew-tea"));
}
