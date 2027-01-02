using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core;
using ModernGoldBox.Core.Combat;
using ModernGoldBox.Core.Items;
using PoolOfRadiance.Core.Items;

namespace PoolOfRadiance.Core.Characters;

/// <summary>RES12.PAS:649-766, RecalcCombatValues, on the rules every game shares.</summary>
public static class PoolCombatValues
{
    // Item kinds an elf is better with (RES12.PAS:100-104): 36, 37 and 41..44.
    private const byte ElfKindLower = 36;
    private const byte ElfKindLow = 37;
    private const byte ElfKindFirst = 41;
    private const byte ElfKindLast = 44;

    private const byte BodyArmorSlot = 2;

    /// <summary>Works out <see cref="PoolCharacter.Combat"/> from the character and its readied items.</summary>
    // SOURCE DEFECT: RES12.PAS:841-857 leaves the strength row unset for a Strength above 25 or a percentile above 100; C#
    // has no such value, so those give no bonus (StrengthRules.Translated).
    // The second attack's damage and the sweep budget (RES12.PAS:706-712, 758-762) are read from the character by the fight.
    public static void Recalculate(PoolCharacter character, BaseItemTable table)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(table);
        var strength = StrengthRules.Translated(character.Score(Ability.Strength), character.ExceptionalStrength);
        // RES12.PAS, StrengthAttackAdjustment and StrengthDamageAdjustment: only for a creature that takes them.
        var strengthToHit = character.UsesStrength ? StrengthRules.ToHitAdjustment(strength) : (sbyte)0;
        var strengthDamage = character.UsesStrength ? StrengthRules.DamageAdjustment(strength) : (sbyte)0;
        var dexterity = character.Score(Ability.Dexterity);
        var slots = PoolInventory.Slots(character, table);
        var combat = character.Combat;

        if (slots[0] is { } weapon)
        {
            var info = table[weapon.Type];
            var user = new WeaponUser(
                character.ToHit, DexterityRules.MissileAdjustment(dexterity), strengthToHit, strengthDamage);
            (combat.ToHit, combat.DamageModifier) = WeaponBonusRules.Apply(
                info.Flags, info.SignedDamageModifier, weapon.Plus, user,
                slots[ReadyRules.ArrowSlot]?.Plus ?? 0, slots[ReadyRules.QuarrelSlot]?.Plus ?? 0,
                (sbyte)(character.Race == Race.Elf && ElfWeapon(weapon.Type) ? 1 : 0));
            combat.DamageRolls = info.DamageRolls;
            combat.DamageSides = info.DamageDice;
        }
        else
        {
            combat.ToHit = unchecked((byte)(character.ToHit + strengthToHit));
            combat.DamageModifier = unchecked((sbyte)(character.BaseDamageModifier + strengthDamage));
            combat.DamageRolls = character.BaseDamageRolls;
            combat.DamageSides = character.BaseDamageSides;
        }

        var armor = new ArmorClassBonuses(DexterityRules.ArmorAdjustment(dexterity));
        var movement = character.Movement;
        foreach (var item in character.Items.Where(item => item.Equipped))
        {
            var info = table[item.Type];
            if (info.Slot == BodyArmorSlot)
            {
                movement = CarryingRules.ArmorMovement(character.Movement, item.Weight, item.Plus);
            }
            armor.Add(info.Slot, info.ArmorBonus, item.Plus, item.SaveBonus);
        }

        combat.Movement = CarryingRules.EncumbranceMovement(
            movement, PoolInventory.CarriedWeight(character), CarryingRules.WeightAllowance(strength));
        (combat.ArmorClass, combat.RearArmorClass) = armor.Totals(character.BaseArmorClass);
        combat.SaveBonus = armor.SaveBonus;
    }

    private static bool ElfWeapon(byte kind) =>
        kind is ElfKindLower or ElfKindLow or (>= ElfKindFirst and <= ElfKindLast);
}
