using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using Krynn.Core.Characters;
using ModernGoldBox.Core;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Combat;

namespace ChampionsOfKrynn.Core.Combat.Shared;

/// <summary>cbtacts.pas (CoK): what the shared attacks ask of CoK's characters and items.</summary>
public sealed class ChampionsAttackResolver(
    ChampionsFightState state,
    TargetFinder<CombatantState> finder,
    ReadiedItemQuery items,
    IRandom random,
    IAttackServices<CombatantState, Item> services)
    : AttackResolver<CombatantState, Item>(state, finder, random, services)
{
    private const int ArmorClassOffset = 60;
    private const int SpiritualHammerEffect = 23;
    private readonly EquipmentRecalculationService recalculation = new(items.BaseItems);

    protected override int CurrentAttackRoll
    {
        get => state.CurrentAttackRoll;
        set => state.CurrentAttackRoll = value;
    }

    protected override bool IsHelpless(CombatantState creature) => CombatActionPolicy.IsHelpless(creature);

    protected override Item? Readied(CombatantState creature) => items.GetReadiedWeapon(creature.Character);

    protected override byte? ReadiedRange(CombatantState creature) =>
        Readied(creature) is { } weapon ? items.BaseItems.Require(weapon.Type).Range : null;

    protected override bool HasRangedWeapon(CombatantState creature) => items.HasRangedWeapon(creature.Character);

    protected override bool HasThrowableWeapon(CombatantState creature) => items.HasThrowableWeapon(creature.Character);

    // charhlp.pas:1636-1660: true for an item found, and for a weapon of properties $0A (the sling), which needs none.
    protected override bool FindDamagingRangedWeapon(CombatantState creature, out Item? weapon)
    {
        weapon = items.FindDamagingRangedWeapon(creature.Character);
        return items.CanDamageAtRange(creature.Character);
    }

    // cbtacts.pas:1331-1336: no weapon, or item type 3, 4, 17..19 or the hoopak. DECIDED (user, 2026-12-23; CB-7): earlier class
    // levels do not count.
    protected override int BackstabLevel(CombatantState attacker) =>
        Readied(attacker) is null or { Type.Value: 3 or 4 or 67 or (>= 17 and <= 19) }
            ? Math.Max(0, (int)attacker.Character.Progression.ClassLevels[(int)CharacterClass.Thief])
            : 0;

    // cbtacts.pas:807-815: the first form takes the weapon's large-target dice.
    protected override void UseLargeTargetDice(CombatantState attacker, Item weapon)
    {
        var definition = items.BaseItems.Require(weapon.Type);
        var runtime = attacker.Character.Runtime;
        runtime.SetCurrentProfile(
            0,
            runtime.CurrentAttacks[0],
            definition.LargeDamageRolls,
            definition.LargeDamageDice,
            unchecked((sbyte)(runtime.CurrentModifiers[0] - definition.SmallDamageModifier + definition.LargeDamageModifier)));
    }

    protected override void RecalcStats(CombatantState creature) => recalculation.Recalculate(creature.Character);

    protected override byte FrontDefense(CombatantState defender) => RawArmorClass(defender.FrontArmorClass);

    protected override byte RearDefense(CombatantState defender) => RawArmorClass(defender.RearArmorClass);

    protected override int AdjustedThac0(CombatantState attacker) => attacker.EffectiveThac0;

    protected override AttackDice Dice(CombatantState attacker, int form)
    {
        var runtime = attacker.Character.Runtime;
        return new(runtime.CurrentRolls[form - 1], runtime.CurrentDice[form - 1], runtime.CurrentModifiers[form - 1]);
    }

    // cbtacts.pas:917-919: the sling and the staff sling.
    protected override bool FiresOwnShot(Item readied) => readied.Type.Value is 28 or 29;

    /// <summary>charhlp.pas:InflictDamage (1308-1339) in combat.</summary>
    public override void InflictDamage(CombatantState creature, byte damage)
    {
        var character = creature.Character;
        var result = HitPointDamage.Apply(character.CurrentHitPoints, damage, character.Status);
        character.Status = result.Status;
        character.CurrentHitPoints = (byte)result.HitPoints;
        if (result.Status == CreatureStatus.Dying && result.Overkill > 0 && state.InCombat)
        {
            creature.DyingTurns = (byte)result.Overkill;
        }

        if (result.IsOut)
        {
            character.InPlay = false;
            if (state.InCombat)
            {
                services.TeamMemberDown((int)creature.Side);
                creature.Initiative = 0;
            }
        }
    }

    // cbtacts.pas:925-949: the primary attacks made use up the weapon's quantity; one that is used up leaves the character.
    protected override void SpendWeapon(CombatantState attacker, Item weapon)
    {
        // DECIDED (user, 2026-12-26): a thrown Spiritual Hammer comes back and stays readied, as in DKK. cbtacts.pas:925-949 removes it
        // like any used-up thrown item, only without a treasure copy (line 930).
        if (weapon.Variant is StandardItemData { Effect: SpiritualHammerEffect } || items.HasReadiedHoopak(attacker.Character))
        {
            return;
        }

        if (weapon.Quantity > 0)
        {
            weapon.SetQuantity(unchecked((byte)(weapon.Quantity - LastOutcome.PrimaryAttacks)));
        }

        if (weapon.Quantity != 0)
        {
            return;
        }

        if (HasThrowableWeapon(attacker))
        {
            state.ThrownTreasure.Add(weapon.Copy(weapon.Id, weapon.Quantity, equipped: false));
        }

        attacker.Character.RemoveItem(weapon.Id);
    }

    private static byte RawArmorClass(int shown) => unchecked((byte)(ArmorClassOffset - shown));
}
