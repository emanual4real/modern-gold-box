using ChampionsOfKrynn.Core.Items;

namespace ChampionsOfKrynn.Core.Magic;

public sealed record SpellMenuSelection(
    IReadOnlyList<SpellId> Spells,
    IReadOnlyList<byte> LevelBreaks,
    IReadOnlyList<SpellMenuEntry>? Entries = null,
    IReadOnlyList<byte>? Counts = null,
    IReadOnlyList<SpellMenuRow>? Rows = null)
{
    public byte GetCount(int index)
    {
        if (index < 0 || index >= Spells.Count)
        {
            throw new ArgumentOutOfRangeException(
                nameof(index),
                "The spell index is outside the menu.");
        }

        if (Counts is null)
        {
            return 1;
        }

        if (Counts.Count != Spells.Count)
        {
            throw new InvalidOperationException(
                "The spell counts do not match the menu spell rows.");
        }

        return Counts[index];
    }

    public IReadOnlyList<Item?> ScrollPointers =>
        Entries is null
            ? []
            : Entries
                .Where(entry => entry.SourceItem is not null)
                .Select(entry => entry.SourceItem)
                .ToArray();
}
