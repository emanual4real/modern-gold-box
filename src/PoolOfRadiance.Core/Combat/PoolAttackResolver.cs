using ModernGoldBox.Core;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Combat;
using ModernGoldBox.Core.Items;
using PoolOfRadiance.Core.Characters;
using PoolOfRadiance.Core.Items;

namespace PoolOfRadiance.Core.Combat;

/// <summary>Pool of Radiance's attacks (OVL13.PAS) on the shared <see cref="AttackResolver{TCreature,TWeapon}"/>.</summary>
public sealed class PoolAttackResolver(
    PoolFight fight,
    TargetFinder<CombatCreature> finder,
    BaseItemTable items,
    IRandom random,
    IAttackServices<CombatCreature, Item> services)
    : AttackResolver<CombatCreature, Item>(fight, finder, random, services)
{
    // OVL13.PAS:1359-1400, IsBackstab: the item kinds that may be in the weapon hand, and the one armor a thief may wear.
    private const byte BackstabKind1 = 7, BackstabKind2 = 8, BackstabKindAbove = 0x22, BackstabKindBelow = 0x26;
    private const byte LeatherArmor = 0x32;
    private const int ArmorSlot = 2;

    // OVL13.PAS:935-946, NoLootCopyAffect: a thrown weapon with this is not left to pick up.
    private const byte NotRecovered = 0x89;

    protected override int CurrentAttackRoll { get; set; }

    // Unimplemented: the effects that leave a creature helpless (sleep, hold), which come with magic (phase 5).
    protected override bool IsHelpless(CombatCreature creature) => false;

    protected override Item? Readied(CombatCreature creature) => PoolInventory.Slots(Character(creature), items)[0];

    protected override byte? ReadiedRange(CombatCreature creature) =>
        Readied(creature) is { } weapon ? items[weapon.Type].Range : null;

    protected override bool HasRangedWeapon(CombatCreature creature) =>
        RangedWeaponRules.HasRangedWeapon(Slots(creature), items);

    protected override bool HasThrowableWeapon(CombatCreature creature) =>
        RangedWeaponRules.HasThrowableWeapon(Slots(creature), items);

    protected override bool FindDamagingRangedWeapon(CombatCreature creature, out Item? weapon) =>
        RangedWeaponRules.FindDamagingRangedWeapon(Slots(creature), items, out weapon);

    private EquippedSlots Slots(CombatCreature creature) => PoolInventory.Slots(Character(creature), items);

    protected override int BackstabLevel(CombatCreature attacker)
    {
        var character = Character(attacker);
        var slots = PoolInventory.Slots(character, items);
        if (slots[ArmorSlot] is { } armor && armor.Type != LeatherArmor)
        {
            return 0;
        }

        return slots[0]?.Type is null or BackstabKind1 or BackstabKind2 or (> BackstabKindAbove and < BackstabKindBelow)
            ? character.Level(CharacterClass.Thief)
            : 0;
    }

    // OVL13.PAS:1390-1394: no size or distance test.
    protected override bool CanBackstab(CombatCreature attacker, CombatCreature defender) =>
        BackstabLevel(attacker) > 0 && defender.AttacksTaken > 1 && AttackFacing.Toward(attacker, defender) == defender.Facing;

    // OVL13.PAS:859: the rear armor class less 2.
    protected override int BackstabDefenseBonus => 2;

    // OVL13.PAS:223-225: the thief level div 4, plus 2.
    protected override int BackstabMultiplier(int thiefLevel) => (thiefLevel / 4) + 2;

    // OVL13.PAS:966, TargetTurnLimit, tested after the attack is counted.
    protected override int DefenderTurnLimit => 3;

    // OVL13.PAS:838-848.
    protected override void UseLargeTargetDice(CombatCreature attacker, Item weapon)
    {
        var info = items[weapon.Type];
        var combat = Character(attacker).Combat;
        combat.DamageRolls = info.DamageRollsLarge;
        combat.DamageSides = info.DamageDiceLarge;
        combat.DamageModifier = unchecked((sbyte)(combat.DamageModifier - info.DamageModifier + info.DamageModifierLarge));
    }

    protected override void RecalcStats(CombatCreature creature) =>
        PoolCombatValues.Recalculate(Character(creature), items);

    protected override byte FrontDefense(CombatCreature defender) => Character(defender).Combat.ArmorClass;

    protected override byte RearDefense(CombatCreature defender) => Character(defender).Combat.RearArmorClass;

    protected override int AdjustedThac0(CombatCreature attacker) => Character(attacker).Combat.ToHit;

    protected override AttackDice Dice(CombatCreature attacker, int form)
    {
        var character = Character(attacker);
        return form == 1
            ? new(character.Combat.DamageRolls, character.Combat.DamageSides, character.Combat.DamageModifier)
            : new(character.SecondaryDamageRolls, character.SecondaryDamageSides, character.SecondaryDamageModifier);
    }

    protected override bool FiresOwnShot(Item readied) => readied.Type == PoolMissile.OwnShot;

    // OVL13.PAS:935-1012, PerformAttack: the first form's attacks come off the stack. An emptied stack leaves the
    // character, and a thrown weapon joins the treasure.
    protected override void SpendWeapon(CombatCreature attacker, Item weapon)
    {
        if (weapon.Quantity > 0)
        {
            weapon.Quantity = unchecked((byte)(weapon.Quantity - LastOutcome.PrimaryAttacks));
        }

        if (weapon.Quantity != 0)
        {
            return;
        }

        if (HasThrowableWeapon(attacker) && weapon.Special != NotRecovered)
        {
            var dropped = weapon.Clone();
            dropped.Equipped = false;
            fight.Dropped.Add(dropped);
        }

        Character(attacker).Items.Remove(weapon);
    }

    // RES12.PAS:1374-1409, ApplyDamage.
    public override void InflictDamage(CombatCreature creature, byte damage)
    {
        var character = Character(creature);
        var result = HitPointDamage.Apply(character.CurrentHitPoints, damage, character.Status);
        character.Status = result.Status;
        character.CurrentHitPoints = (byte)result.HitPoints;
        if (result.Status == CreatureStatus.Dying && result.Overkill > 0)
        {
            creature.DyingTurns = (byte)result.Overkill;
        }

        if (result.IsOut)
        {
            creature.Initiative = 0;
        }
    }

    private static PoolCharacter Character(CombatCreature creature) => (PoolCharacter)creature.Character;
}
