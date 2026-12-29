namespace ModernGoldBox.Core.Items;

/// <summary>
/// What the readied weapon shoots or throws: charhlp.pas (DKK, 1583-1633) HasRangedWeapon, HasThrowableWeapon and
/// FindDamagingRangedWeapon, and Pool of Radiance's RES12.PAS, IsRangedWeapon, RangedWeaponCanMelee and ChooseAttackItem.
/// </summary>
public static class RangedWeaponRules
{
    // Flags of a base item (types.pas, DKK, TBaseItem.flags): $10 is thrown, $08 fires ammunition, $01 of those uses
    // arrows and $80 quarrels; a thrown weapon that is also marked $04 is throwable at point-blank range.
    private const byte ThrownMissile = 0x14;
    private const byte Thrown = 0x10;
    private const byte UsesAmmunition = 0x08;
    private const byte UsesArrows = 0x01;
    private const byte UsesQuarrels = 0x80;
    private const byte NeedsNoAmmunition = 0x0A;

    /// <summary>The readied weapon has a range above 1.</summary>
    public static bool HasRangedWeapon(EquippedSlots slots, BaseItemTable table)
    {
        ArgumentNullException.ThrowIfNull(slots);
        ArgumentNullException.ThrowIfNull(table);
        return slots[0] is { } weapon && table[weapon.Type].Range > 1;
    }

    /// <summary>A ranged weapon that is thrown (flags $14 in full), which also strikes in melee.</summary>
    public static bool HasThrowableWeapon(EquippedSlots slots, BaseItemTable table) =>
        HasRangedWeapon(slots, table) && (table[slots[0]!.Type].Flags & ThrownMissile) == ThrownMissile;

    /// <summary>
    /// The item that does the damage of a ranged attack: the weapon itself when it is thrown, else the arrows (flag $01)
    /// or the quarrels (flag $80) of a weapon that fires ammunition, or none.
    /// </summary>
    /// <param name="selected">The item, or null.</param>
    /// <returns>True when an item is found, and also for a weapon whose flags are exactly $0A, which needs no ammunition.</returns>
    public static bool FindDamagingRangedWeapon(EquippedSlots slots, BaseItemTable table, out Item? selected)
    {
        ArgumentNullException.ThrowIfNull(slots);
        ArgumentNullException.ThrowIfNull(table);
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
                    selected = slots[ReadyRules.ArrowSlot];
                }

                if ((flags & UsesQuarrels) != 0)
                {
                    selected = slots[ReadyRules.QuarrelSlot];
                }
            }
        }

        return selected is not null || flags == NeedsNoAmmunition;
    }
}
