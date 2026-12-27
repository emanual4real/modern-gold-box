using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;

namespace ChampionsOfKrynn.Core.Magic;

public sealed class SpellCastSelectionBuilder
{
    private readonly ScrollIdentificationService scrolls;

    public SpellCastSelectionBuilder(
        BaseItemCatalog? baseItems = null)
    {
        scrolls = new(baseItems);
    }

    public IReadOnlyList<SpellCastSelection> Build(
        Character character,
        bool inCombat)
    {
        ArgumentNullException.ThrowIfNull(character);
        var result = new List<SpellCastSelection>();
        foreach (var memorized in character.Spells.Memorized)
        {
            if (memorized is { Pending: false } &&
                MagicSpellRules.ClassCanCastSpell(
                    character,
                    memorized.Spell,
                    inCombat))
            {
                result.Add(new(
                    memorized.Spell,
                    SpellCastSource.Memorized));
            }
        }

        foreach (var item in character.Inventory)
        {
            if (!ScrollCastingRules.IsReadable(item) ||
                !scrolls.CanRead(character, item) ||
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
        if (scrollSpell.Spell.ChampionsNumber > 0)
        {
            result.Add(new(
                scrollSpell.Spell,
                SpellCastSource.FromItem(item)));
        }
    }
}
