using ModernGoldBox.Core.Items;
using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;

namespace DeathKnightsOfKrynn.Core.Magic;

/// <summary>viewchar.pas:UseItem (762-830): the rules of casting a spell through an item, without its screens (camp or combat).</summary>
// Unimplemented: the combat half of UseItem (viewchar.pas:785-787, 817-820: DisplayCombatInterface when not quick fight, the "Item:" line,
// and CharHlp.EndActions after a spell with combatOk); they belong to the combat screens (E2).
public static class ItemUseRules
{
    private const int Cleric = 0;
    private const int Mage = 5;
    private const int Thief = 6;

    /// <summary>
    /// viewchar.pas:792-797 and 767-775: the spell a use of the item casts: a scroll's is chosen from its list (0 here, the caller picks);
    /// another item with an effect below $80 casts that effect (low seven bits); anything else 0.
    /// </summary>
    public static byte EffectSpell(Item item) =>
        !ItemRules.ItemReadable(item) && item.Effect > 0 && item.Special < 0x80 ? (byte)(item.Effect & 0x7F) : (byte)0;

    /// <summary>
    /// viewchar.pas:799-808: whether a character may cast from a scroll: a mage or a cleric always, a thief above level 9 when
    /// <paramref name="percentRoll"/> (1d100) is 75 or less; anyone else says "oops!". Items other than scrolls always cast.
    /// </summary>
    public static bool MayCast(DeathKnightsCharacter character, Item item, Func<int> percentRoll)
    {
        if (!ItemRules.ItemReadable(item))
        {
            return true;
        }
        var levels = character.Progression.ClassLevels;
        return levels[Mage] > 0 || levels[Cleric] > 0 || (levels[Thief] > 9 && percentRoll() <= 75);
    }

    /// <summary>
    /// viewchar.pas:822-830: what the use spent once the spell was cast: a scroll loses the spell (and goes when empty); another item with
    /// charges loses one from its stack, or a charge, and goes with its last.
    /// </summary>
    public static void Spend(DeathKnightsCharacter character, int itemIndex, byte spell)
    {
        if (itemIndex < 0 || itemIndex >= character.Items.Count)
        {
            return;
        }
        var used = character.Items[itemIndex];
        if (ItemRules.ItemReadable(used))
        {
            ScrollRules.RemoveSpellFromScroll(character, used, spell);
            return;
        }
        if (used.Charges == 0)
        {
            return;
        }
        var items = character.Items.ToList();
        if (used.Quantity > 1)
        {
            items[itemIndex] = used.With(_w => { _w.Quantity = (byte)(used.Quantity - 1); });
        }
        else if (used.Charges - 1 == 0)
        {
            items.RemoveAt(itemIndex);
        }
        else
        {
            items[itemIndex] = used.With(_w => { _w.Charges = (byte)(used.Charges - 1); });
        }
        character.Items = items;
    }
}
