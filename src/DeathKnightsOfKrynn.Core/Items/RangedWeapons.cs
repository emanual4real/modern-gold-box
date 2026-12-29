using ModernGoldBox.Core.Items;
using DeathKnightsOfKrynn.Core.Characters;

namespace DeathKnightsOfKrynn.Core.Items;

/// <summary>charhlp.pas (DKK): HasRangedWeapon, HasThrowableWeapon and FindDamagingRangedWeapon, lines 1583-1633.</summary>
public static class RangedWeapons
{
    private const byte Hoopak = 67;

    /// <summary>charhlp.pas:1583-1590. The readied weapon has a range above 1.</summary>
    public static bool HasRangedWeapon(DeathKnightsCharacter character, BaseItemTable table) =>
        RangedWeaponRules.HasRangedWeapon(DeathKnightsSlots.Of(character, table), table);

    /// <summary>charhlp.pas:1602-1610. A ranged weapon that is thrown, or the hoopak.</summary>
    public static bool HasThrowableWeapon(DeathKnightsCharacter character, BaseItemTable table)
    {
        var slots = DeathKnightsSlots.Of(character, table);
        return RangedWeaponRules.HasThrowableWeapon(slots, table) ||
            (RangedWeaponRules.HasRangedWeapon(slots, table) && slots[0]!.Type == Hoopak);
    }

    /// <summary>charhlp.pas:1612-1633. See <see cref="RangedWeaponRules.FindDamagingRangedWeapon"/>.</summary>
    public static bool FindDamagingRangedWeapon(DeathKnightsCharacter character, BaseItemTable table, out Item? selected) =>
        RangedWeaponRules.FindDamagingRangedWeapon(DeathKnightsSlots.Of(character, table), table, out selected);
}
