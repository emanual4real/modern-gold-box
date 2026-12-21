using ChampionsOfKrynn.Core.Items;

namespace ChampionsOfKrynn.Core.Combat;

public static class CombatWeaponProfileFactory
{
    public static CombatWeaponProfile Create(
        ItemTypeId type,
        BaseItemDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        if (definition.Slot != 0)
        {
            throw new ArgumentException(
                "Only weapon-slot base items can produce combat profiles.",
                nameof(definition));
        }

        var ranged = (definition.Properties & 0x18) != 0;
        // charhlp.pas:1649-1657 FindDamagingRangedWeapon: an ammunition
        // weapon draws from slot 11 or 12, except properties exactly $0A
        // (the sling, types 28 and 29), which fires with no item.
        var usesAmmunition =
            (definition.Properties & 0x08) != 0 &&
            definition.Properties != 0x0A;
        return new(
            Math.Max(definition.RateOfFire, (byte)2),
            RequirePositive(definition.SmallDamageRolls),
            RequirePositive(definition.SmallDamageDice),
            definition.SmallDamageModifier,
            // cbtacts.pas:1335-1336 IsBackstab: the hoopak and item types
            // 3, 4 and 17..19.
            BackstabCapable: type.Value is 3 or 4 or >= 17 and <= 19 ||
                type == KnownItemTypes.Hoopak,
            Range: definition.Range,
            Ranged: ranged,
            ConsumesAmmunition: usesAmmunition,
            LargeDamageDice: definition.LargeDamageRolls,
            LargeDamageSides: definition.LargeDamageDice,
            LargeDamageModifier: definition.LargeDamageModifier,
            Throwable: (definition.Properties & 0x14) == 0x14 ||
                type == KnownItemTypes.Hoopak,
            DefenseFlags: definition.DefenseFlags,
            ItemType: type);
    }

    private static byte RequirePositive(byte value)
    {
        if (value == 0)
        {
            throw new InvalidOperationException(
                "A combat weapon requires nonzero damage dice and sides.");
        }

        return value;
    }
}
