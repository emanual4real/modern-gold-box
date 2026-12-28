namespace ModernGoldBox.Core.Magic;

/// <summary>A line of a spell list: a level's heading, or a spell's entry with the number of copies it stands for.</summary>
public readonly record struct SpellListLine<T>(bool IsHeading, byte Level, T? Entry, byte Count);

/// <summary>
/// How magic.pas lays out its spell lists, the same in CoK and DKK: GenerateSpellList with AddSpellToList (CoK; InsertSpellEntry in DKK)
/// and AddScrollSpellLine. The games supply the entries, the spell each one holds and its level.
/// </summary>
public static class SpellListLines
{
    /// <summary>gdconsts.pas spellLevelLabels, by spell level 0..9.</summary>
    public static IReadOnlyList<string> LevelLabels { get; } =
        ["Special", "1st Level", "2nd Level", "3rd Level", "4th Level", "5th Level", "6th Level", "7th Level", "8th Level", "9th Level"];

    /// <summary>A spell's line: a star when it waits on a rest, its name, and how many copies the line stands for.</summary>
    public static string SpellText(bool waiting, string name, byte count = 1) =>
        (waiting ? " *" : "  ") + name + (count > 1 ? " (" + count + ")" : "");

    /// <summary>
    /// The memorized, known and learnable lists: sorted by level, the spells of one level in the order first offered, one line for all
    /// copies of a spell, and a heading in front of each level. A line holds the copy offered last (it decides the star).
    /// </summary>
    public static IReadOnlyList<SpellListLine<T>> Grouped<T>(IEnumerable<T> offered, Func<T, int> spell, Func<T, byte> level)
    {
        ArgumentNullException.ThrowIfNull(offered);
        ArgumentNullException.ThrowIfNull(spell);
        ArgumentNullException.ThrowIfNull(level);
        var spells = new List<SpellListLine<T>>();
        foreach (var entry in offered)
        {
            var kind = level(entry);
            var held = spells.FindIndex(line => spell(line.Entry!) == spell(entry));
            if (held >= 0)
            {
                spells[held] = spells[held] with { Entry = entry, Count = unchecked((byte)(spells[held].Count + 1)) };
                continue;
            }

            var at = spells.FindIndex(line => line.Level > kind);
            spells.Insert(at < 0 ? spells.Count : at, new(false, kind, entry, 1));
        }

        var lines = new List<SpellListLine<T>>();
        byte? previous = null;
        foreach (var line in spells)
        {
            if (line.Level != previous)
            {
                lines.Add(new(true, line.Level, default, 0));
                previous = line.Level;
            }

            lines.Add(line);
        }

        return lines;
    }

    /// <summary>
    /// The scroll lists: one line for each entry in the order given, with a heading where the level differs from the entry before. The
    /// first entry is compared with level 0.
    /// </summary>
    public static IReadOnlyList<SpellListLine<T>> InOrder<T>(IEnumerable<T> entries, Func<T, byte> level)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(level);
        var lines = new List<SpellListLine<T>>();
        byte previous = 0;
        foreach (var entry in entries)
        {
            var kind = level(entry);
            if (kind != previous)
            {
                lines.Add(new(true, kind, default, 0));
                previous = kind;
            }

            lines.Add(new(false, kind, entry, 1));
        }

        return lines;
    }
}
