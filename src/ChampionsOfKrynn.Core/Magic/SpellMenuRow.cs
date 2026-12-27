using ModernGoldBox.Core.Magic;
namespace ChampionsOfKrynn.Core.Magic;

public sealed record SpellMenuRow
{
    private SpellMenuRow(
        byte? level,
        SpellMenuEntry? entry,
        byte count)
    {
        Level = level;
        Entry = entry;
        Count = count;
    }

    public byte? Level { get; }

    public SpellMenuEntry? Entry { get; }

    public byte Count { get; }

    public bool IsHeader => Level is not null;

    public string LevelName =>
        Level is byte level && level < SpellListLines.LevelLabels.Count
            ? SpellListLines.LevelLabels[level]
            : throw new InvalidOperationException(
                "The spell menu row has no valid level.");

    public static SpellMenuRow Header(byte level) =>
        new(level, null, 1);

    public static SpellMenuRow Spell(
        SpellMenuEntry entry,
        byte count = 1)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return new(null, entry, count);
    }
}
