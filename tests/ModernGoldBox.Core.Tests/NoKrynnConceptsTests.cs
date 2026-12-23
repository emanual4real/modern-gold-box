using System.Reflection;

namespace ModernGoldBox.Core.Tests;

/// <summary>
/// ModernGoldBox.Core serves any game, so the Krynn-only concepts (the Knight
/// class and its orders, the robe orders, the moons and the cleric deities)
/// must live in Krynn.Core, not here (CLAUDE.md, "Layers and overrides").
/// </summary>
public sealed class NoKrynnConceptsTests
{
    private static readonly string[] Forbidden =
    [
        "Kender", "Silvanesti", "Qualinesti", "Knight", "Knights", "Solamnic", "Robe", "Robes", "Solinari", "Lunitari", "Nuitari", "Moon", "Moons",
        "Paladine", "Majere", "Kiri", "Jolith", "Mishakal", "Sirrion", "Reorx", "Shinare", "Deity", "Deities",
    ];

    [Fact]
    public void CoreNamesNoKrynnOnlyConcept()
    {
        var names = typeof(GameClock).Assembly
            .GetTypes()
            .SelectMany(type => new[] { type.Name }
                .Concat(type.GetMembers(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
                    .Where(member => !member.Name.StartsWith('<'))
                    .Select(member => type.Name + "." + member.Name)))
            .Where(name => Words(name).Any(word => Forbidden.Contains(word, StringComparer.OrdinalIgnoreCase)))
            .ToList();

        Assert.Empty(names);
    }

    // Whole PascalCase words, so "PlacementProbe" does not count as "Robe".
    private static IEnumerable<string> Words(string name) =>
        System.Text.RegularExpressions.Regex.Matches(name, "[A-Z][a-z0-9]*|[a-z0-9]+").Select(match => match.Value);
}
