namespace ChampionsOfKrynn.Core.Magic;

public sealed class SpellSelectionService
{
    public SpellId? Select(
        SpellMenuSelection selection,
        int index)
    {
        ArgumentNullException.ThrowIfNull(selection);
        if (selection.Spells.Count == 0)
        {
            return null;
        }

        if (index < 0 ||
            index >= selection.Spells.Count)
        {
            throw new ArgumentOutOfRangeException(
                nameof(index),
                "The selected spell index is outside the menu.");
        }

        return selection.Spells[index];
    }

    public SpellId? SelectById(
        SpellMenuSelection selection,
        SpellId spell)
    {
        ArgumentNullException.ThrowIfNull(selection);
        return selection.Spells.Contains(spell)
            ? spell
            : null;
    }

    public SpellMenuEntry? SelectEntry(
        SpellMenuSelection selection,
        int index)
    {
        ArgumentNullException.ThrowIfNull(selection);
        var entries = selection.Entries ??
            throw new InvalidOperationException(
                "The menu selection has no source-aware entries.");
        return SelectCore(entries, index);
    }

    private static T SelectCore<T>(
        IReadOnlyList<T> entries,
        int index)
    {
        if (index < 0 || index >= entries.Count)
        {
            throw new ArgumentOutOfRangeException(
                nameof(index),
                "The selected spell index is outside the menu.");
        }

        return entries[index];
    }
}
