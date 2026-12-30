using System.Xml.Linq;

namespace Krynn.Core.Tests;

/// <summary>The layer rules of CLAUDE.md, checked on the project files of src/.</summary>
public sealed class ProjectReferenceRulesTests
{
    // Hosts that join the games on purpose: the application, the developer tool (CoK's party-save editor), and the
    // bridge that converts one game's files for another.
    private static readonly string[] Bridges = ["ModernGoldBox.Desktop", "ModernGoldBox.App", "ModernGoldBox.Import"];

    private static readonly string[] Games = ["ChampionsOfKrynn", "DeathKnightsOfKrynn", "PoolOfRadiance", "PoolsOfDarkness"];

    [Fact]
    public void AGameNeverReferencesAnotherGame()
    {
        var offenders = References()
            .Where(pair => GameOf(pair.Project) is { } game && GameOf(pair.Reference) is { } other && game != other)
            .Select(pair => $"{pair.Project} -> {pair.Reference}");

        Assert.Empty(offenders);
    }

    [Fact]
    public void LowerLayersNeverReferenceHigherOnes()
    {
        var offenders = References()
            .Where(pair => !Bridges.Contains(pair.Project))
            .Where(pair =>
                (pair.Project.StartsWith("ModernGoldBox.", StringComparison.Ordinal) &&
                    (pair.Reference.StartsWith("Krynn.", StringComparison.Ordinal) || GameOf(pair.Reference) is not null)) ||
                (pair.Project.StartsWith("Krynn.", StringComparison.Ordinal) && GameOf(pair.Reference) is not null))
            .Select(pair => $"{pair.Project} -> {pair.Reference}");

        Assert.Empty(offenders);
    }

    [Fact]
    public void ForgottenRealmsGamesNeverReferenceKrynn()
    {
        var offenders = References()
            .Where(pair => GameOf(pair.Project) is "PoolOfRadiance" or "PoolsOfDarkness" && pair.Reference.StartsWith("Krynn.", StringComparison.Ordinal))
            .Select(pair => $"{pair.Project} -> {pair.Reference}");

        Assert.Empty(offenders);
    }

    private static string? GameOf(string project) =>
        Games.FirstOrDefault(game => project.StartsWith(game + ".", StringComparison.Ordinal));

    private static IEnumerable<(string Project, string Reference)> References()
    {
        var root = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(root, "ModernGoldBox.slnx")))
        {
            root = Path.GetDirectoryName(root) ?? throw new InvalidOperationException("Repository root not found.");
        }

        foreach (var file in Directory.EnumerateFiles(Path.Combine(root, "src"), "*.csproj", SearchOption.AllDirectories))
        {
            var project = Path.GetFileNameWithoutExtension(file);
            foreach (var reference in XDocument.Load(file).Descendants("ProjectReference"))
            {
                var include = (string?)reference.Attribute("Include") ?? "";
                yield return (project, Path.GetFileNameWithoutExtension(include.Replace('\\', '/')));
            }
        }
    }
}
