using ModernGoldBox.Core.Magic;

namespace ModernGoldBox.Core.Tests;

// magic.pas (CoK and DKK): GenerateSpellList, AddSpellToList/InsertSpellEntry and AddScrollSpellLine.
public sealed class SpellListLinesTests
{
    // An entry is (spell, level, marked).
    private static string Show(IEnumerable<SpellListLine<(int Spell, byte Level, bool Marked)>> lines) =>
        string.Join(' ', lines.Select(line => line.IsHeading
            ? $"L{line.Level}"
            : $"{line.Entry.Spell}{(line.Entry.Marked ? "*" : "")}x{line.Count}"));

    [Fact]
    public void AGroupedListSortsByLevelCountsRepeatsAndKeepsTheLastCopy()
    {
        var lines = SpellListLines.Grouped<(int Spell, byte Level, bool Marked)>(
            [(7, 2, false), (3, 1, false), (1, 1, false), (3, 1, true), (9, 0, false)], entry => entry.Spell, entry => entry.Level);

        Assert.Equal("L0 9x1 L1 3*x2 1x1 L2 7x1", Show(lines));
    }

    [Fact]
    public void AnOrderedListKeepsEveryEntryAndHeadsEachChangeOfLevel()
    {
        var lines = SpellListLines.InOrder<(int Spell, byte Level, bool Marked)>(
            [(9, 0, false), (7, 2, false), (7, 2, true), (3, 1, false), (8, 2, false)], entry => entry.Level);

        Assert.Equal("9x1 L2 7x1 7*x1 L1 3x1 L2 8x1", Show(lines));
    }

    [Fact]
    public void NothingOfferedGivesNoLines()
    {
        Assert.Empty(SpellListLines.Grouped<int>([], spell => spell, _ => 1));
        Assert.Empty(SpellListLines.InOrder<int>([], _ => 1));
    }
}
