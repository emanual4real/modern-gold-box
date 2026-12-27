using ModernGoldBox.Core.Items;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Items;
using Krynn.Core.Combat;

namespace DeathKnightsOfKrynn.Core.Combat;

/// <summary>DKK's records for <see cref="WeaponAndArmorRules"/> (combatai.pas:583-722).</summary>
// Audited 2026-12-23: ToggleReadyItem, RecalcStats, CountTargets and RecalcAttacksLeft are ported (CreatureEquipment,
// CharacterStats, AttackRates) and wired in FightAiServices. Unimplemented: CharHlp.CombatPrintCreatureInfo, the screen's.
public static class WeaponAndArmorEquipper
{
    /// <summary>Re-equips a creature with its best usable weapon and shield.</summary>
    /// <param name="character">The creature's character as it stands before the routine runs.</param>
    /// <param name="target">The creature's target, which holy water is scored against; or null.</param>
    // PORT DEFECT: the items are read once, at the start, as the source reads them before any item is toggled.
    public static void Equip(
        DeathKnightsCharacter character,
        BaseItemTable table,
        DeathKnightsCharacter? target,
        IEquipmentServices<Item> services)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(table);
        var unarmed = character.Combat.Unarmed[0];
        var wielder = new ArmingWielder(
            character.Combat.ClassMask,
            unchecked((byte)character.Identity.Alignment),
            unarmed.Rolls,
            unarmed.Dice,
            unarmed.Modifier);
        WeaponAndArmorRules.Equip(
            wielder,
            [.. character.Items],
            item => Describe(table, item),
            target is { Combat.LevelUndead: > 0 },
            services);
    }

    /// <summary>An item as the rule reads it.</summary>
    public static ArmingItem Describe(BaseItemTable table, Item item)
    {
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(item);
        var info = table[item.Type];
        return new(
            item.Type,
            info.Slot,
            info.Hands,
            info.ClassMask,
            info.Flags,
            info.Range,
            info.RateOfFire,
            info.DamageRolls,
            info.DamageDice,
            info.SignedDamageModifier,
            item.Plus,
            item.Cursed,
            item.Effect,
            item.Special);
    }
}
