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
}
