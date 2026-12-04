using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;

namespace ChampionsOfKrynn.Core.Magic;

public sealed class SpellCastSelectionBuilder
{
    public IReadOnlyList<SpellCastSelection> Build(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);
        var result = new List<SpellCastSelection>();
        foreach (var memorized in character.Spells.Memorized)
        {
            if (memorized is { Pending: false })
            {
                result.Add(new(
                    memorized.Spell,
                    SpellCastSource.Memorized));
            }
        }

        foreach (var item in character.Inventory)
        {
            if (!ScrollCastingRules.IsReadable(item) ||
                item.Variant is not ScrollData scroll)
            {
                continue;
            }

            AddScrollSpell(result, scroll.First, item);
            AddScrollSpell(result, scroll.Second, item);
            AddScrollSpell(result, scroll.Third, item);
        }

        return result;
    }

    private static void AddScrollSpell(
        ICollection<SpellCastSelection> result,
        ScrollSpell scrollSpell,
        Item item)
    {
        if (scrollSpell.Spell.Value > 0)
        {
            result.Add(new(
                scrollSpell.Spell,
                SpellCastSource.FromItem(item)));
        }
    }
}
