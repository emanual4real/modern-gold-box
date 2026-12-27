using ModernGoldBox.Core.Items;
using DeathKnightsOfKrynn.Core.Characters;

namespace DeathKnightsOfKrynn.Core.Items;

/// <summary>charhlp.pas (DKK): HasRangedWeapon, HasThrowableWeapon and FindDamagingRangedWeapon, lines 1583-1633.</summary>
public static class RangedWeapons
{
    private const byte Hoopak = 67;

    // Flags of a base item (types.pas, DKK, TBaseItem.flags): $10 is thrown, $08 fires ammunition, $01 of those uses
    // arrows and $80 quarrels; a thrown weapon that is also marked $04 is throwable at point-blank range.
    private const byte ThrownMissile = 0x14;
    private const byte Thrown = 0x10;
    private const byte UsesAmmunition = 0x08;
    private const byte UsesArrows = 0x01;
    private const byte UsesQuarrels = 0x80;
    private const byte NeedsNoAmmunition = 0x0A;

    /// <summary>charhlp.pas:1583-1590. The readied weapon has a range above 1.</summary>
    public static bool HasRangedWeapon(DeathKnightsCharacter character, BaseItemTable table) =>
        DeathKnightsSlots.Of(character, table)[0] is { } weapon && table[weapon.Type].Range > 1;

    /// <summary>charhlp.pas:1602-1610. A ranged weapon that is thrown (flags $14 in full), or the hoopak.</summary>
    public static bool HasThrowableWeapon(DeathKnightsCharacter character, BaseItemTable table) =>
        HasRangedWeapon(character, table) &&
        DeathKnightsSlots.Of(character, table)[0] is { } weapon &&
        ((table[weapon.Type].Flags & ThrownMissile) == ThrownMissile || weapon.Type == Hoopak);

    /// <summary>
    /// charhlp.pas:1612-1633. Finds the item that does the damage of a ranged attack: the weapon itself when it is
    /// thrown, else the arrows (flag $01) or the quarrels (flag $80) of a weapon that fires ammunition, or none.
    /// </summary>
    /// <param name="selected">The item, or null.</param>
    /// <returns>
    /// True when an item is found, and also for a weapon whose flags are exactly $0A, which needs no ammunition.
    /// </returns>
    public static bool FindDamagingRangedWeapon(DeathKnightsCharacter character, BaseItemTable table, out Item? selected)
    {
        var slots = DeathKnightsSlots.Of(character, table);
        selected = null;
        byte flags = 0;
        if (slots[0] is { } weapon)
        {
            flags = table[weapon.Type].Flags;
            if ((flags & Thrown) != 0)
            {
                selected = weapon;
            }

            if ((flags & UsesAmmunition) != 0)
            {
                if ((flags & UsesArrows) != 0)
                {
                    selected = slots[11];
                }

                if ((flags & UsesQuarrels) != 0)
                {
                    selected = slots[12];
                }
            }
        }

        return selected is not null || flags == NeedsNoAmmunition;
    }
}
