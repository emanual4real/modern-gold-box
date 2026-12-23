using Krynn.Core.Characters;
using Krynn.Core.Moons;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Magic;

public static class ScrollCastingRules
{
    public static bool IsReadable(Item item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return item.Type.Value is 39 or 40 &&
            item.Variant is ScrollData;
    }

    public static bool ContainsSpell(Item item, SpellId spell)
    {
        if (item.Variant is not ScrollData scroll)
        {
            return false;
        }

        return scroll.First.Spell == spell ||
            scroll.Second.Spell == spell ||
            scroll.Third.Spell == spell;
    }

    public static bool MatchesRobeOrder(
        Character character,
        Item item)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(item);
        return RobeRules.ScrollSuits((byte)character.Identity.RobeOrder, (byte)item.UnidentifiedMask);
    }

    public static bool CanUse(
        Character character,
        IRandom random)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(random);
        if (character.Progression.EffectiveLevel(
                (int)CharacterClass.Cleric) > 0 ||
            character.Progression.EffectiveLevel(
                (int)CharacterClass.Mage) > 0)
        {
            return true;
        }

        return character.Progression.EffectiveLevel(
                (int)CharacterClass.Thief) > 9 &&
            random.Next(1, 100) <= 75;
    }
}
