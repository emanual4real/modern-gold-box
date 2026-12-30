using ModernGoldBox.Core.Items;
using ModernGoldBox.Core.Magic;
using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Items;
using ModernGoldBox.Core;

namespace DeathKnightsOfKrynn.Core.Combat;

/// <summary>The shared attack's services, for DKK's creatures and items.</summary>
// FightAiServices answers the effects (TriggerEffectsWithCondition, RemoveInvisibility, RemoveEffectsHp0).
// Audited 2026-12-23: RemoveSpell and the zone's attack modifiers are ported (FightAiServices). Unimplemented: the displays and sounds of
// CbtActs.ProcessAttackResult, CbtMap.CombatIconVisible, CbtMap.CreatureDowned and CbtActs.AnimateMissile are the screen's (CombatView).
public interface IAttackServices : IAttackServices<RoundCreature, Item>
{
}

/// <summary>cbtacts.pas (DKK): what the shared attacks ask of DKK's characters and items.</summary>
public sealed class AttackResolver(
    CombatState state,
    TargetFinder finder,
    BaseItemTable table,
    byte partyMoveModifier,
    IRandom random,
    IAttackServices services)
    : AttackResolver<RoundCreature, Item>(state, finder, random, services)
{
    private const int ArmorClassOffset = 60;
    private const byte Hoopak = 67;
    private const byte SpiritualHammer = 23;

    /// <summary>charhlp.pas:IsHelpless: a helpless effect (<see cref="HelplessRules"/>).</summary>
    public static bool IsHelpless(DeathKnightsCharacter character) =>
        character.Effects.Any(effect => HelplessRules.IsHelplessEffect((EffectKind)effect.Id));

    protected override int CurrentAttackRoll
    {
        get => state.CurrentAttackRoll;
        set => state.CurrentAttackRoll = value;
    }

    protected override bool IsHelpless(RoundCreature creature) => IsHelpless(creature.Character);

    protected override Item? Readied(RoundCreature creature) => DeathKnightsSlots.Of(creature.Character, table)[0];

    protected override byte? ReadiedRange(RoundCreature creature) =>
        Readied(creature) is { } weapon ? table[weapon.Type].Range : null;

    protected override bool HasRangedWeapon(RoundCreature creature) => RangedWeapons.HasRangedWeapon(creature.Character, table);

    protected override bool HasThrowableWeapon(RoundCreature creature) => RangedWeapons.HasThrowableWeapon(creature.Character, table);

    protected override bool FindDamagingRangedWeapon(RoundCreature creature, out Item? weapon) =>
        RangedWeapons.FindDamagingRangedWeapon(creature.Character, table, out weapon);

    // cbtacts.pas:1262-1268: no weapon, or a small blade (item types 3, 4, 17..19) or the hoopak.
    protected override int BackstabLevel(RoundCreature attacker) =>
        Readied(attacker) is null or { Type: Hoopak or 3 or 4 or (> 16 and < 20) }
            ? Math.Max(0, (int)attacker.Character.Progression.ClassLevels[(int)CharacterClass.Thief])
            : 0;

    protected override void UseLargeTargetDice(RoundCreature attacker, Item held)
    {
        var weapon = table[held.Type];
        var current = attacker.Character.Combat.Current.ToArray();
        current[0] = current[0].With(profile =>
        {
            profile.Rolls = weapon.DamageRollsLarge;
            profile.Dice = weapon.DamageDiceLarge;
            profile.Modifier = unchecked((sbyte)(current[0].Modifier - (sbyte)weapon.DamageModifier + (sbyte)weapon.DamageModifierLarge));
        });
        attacker.Character.Combat.Current = current;
    }

    protected override void RecalcStats(RoundCreature creature) =>
        CharacterStats.Recalculate(creature.Character, table, partyMoveModifier);

    protected override byte FrontDefense(RoundCreature defender) => RawArmorClass(defender.Character.Combat.FrontArmorClass);

    protected override byte RearDefense(RoundCreature defender) => RawArmorClass(defender.Character.Combat.RearArmorClass);

    protected override int AdjustedThac0(RoundCreature attacker) => attacker.Character.Combat.AdjustedThac0;

    protected override AttackDice Dice(RoundCreature attacker, int form)
    {
        var profile = attacker.Character.Combat.Current[form - 1];
        return new(profile.Rolls, profile.Dice, profile.Modifier);
    }

    protected override bool FiresOwnShot(Item readied) => readied.Type is 28 or 29;

    /// <summary>
    /// charhlp.pas:InflictDamage, lines 1323-1351, in combat: <see cref="CombatRolls.InflictDamage"/>, and for a creature
    /// that goes dying, the turns it has left; for one that goes out, its team's count and its initiative.
    /// </summary>
    public override void InflictDamage(RoundCreature creature, byte damage) =>
        InflictDamage(creature, damage, state.InCombat, services.TeamMemberDown);

    /// <summary>charhlp.pas:InflictDamage as <see cref="InflictDamage(RoundCreature, byte)"/>, for a caller with no resolver.</summary>
    public static void InflictDamage(RoundCreature creature, byte damage, bool inCombat, Action<int> teamMemberDown)
    {
        var hitPoints = creature.Character.HitPoints.Current;
        var overkill = hitPoints >= damage ? 0 : damage - hitPoints;
        CombatRolls.InflictDamage(creature.Character, damage);
        var updated = creature.Character;
        if (overkill > 0 && updated.Status == CreatureStatus.Dying && inCombat)
        {
            creature.DyingTurns = (byte)overkill;
        }

        if (updated.Status is not (CreatureStatus.Okay or CreatureStatus.Animated) && inCombat)
        {
            teamMemberDown(updated.Combat.Side);
            creature.Initiative = 0;
        }
    }

    // cbtacts.pas:926-957: the primary attacks made use up the weapon's quantity; one that is used up leaves the character.
    protected override void SpendWeapon(RoundCreature attacker, Item weapon)
    {
        // DECIDED (user, 2026-12-26): a thrown Spiritual Hammer comes back and stays readied. cbtacts.pas:927-956 (DKK) removes it like any
        // used-up thrown item, only without dropping it into the treasure.
        if (weapon.Effect == SpiritualHammer)
        {
            return;
        }

        var character = attacker.Character;
        var hoopak = DeathKnightsSlots.Of(character, table)[0] is { Type: Hoopak };
        if (hoopak)
        {
            return;
        }

        var index = IndexOf(character, weapon);
        var current = character.Items[index];
        if (current.Quantity > 0)
        {
            current = current.With(_w => { _w.Quantity = unchecked((byte)(current.Quantity - LastOutcome.PrimaryAttacks)); });
            var items = character.Items.ToArray();
            items[index] = current;
            attacker.Character.Items = items;
            character = attacker.Character;
        }

        if (current.Quantity != 0)
        {
            return;
        }

        if (RangedWeapons.HasThrowableWeapon(character, table))
        {
            state.Treasure.Drop(current.With(_w => { _w.Equipped = false; }));
        }

        attacker.Character.Items = character.Items.Where((_, position) => position != index).ToArray();
    }

    private static int IndexOf(DeathKnightsCharacter character, Item item)
    {
        for (var index = 0; index < character.Items.Count; index++)
        {
            if (ReferenceEquals(character.Items[index], item) || character.Items[index] == item)
            {
                return index;
            }
        }

        throw new ArgumentException("The weapon is not one of the attacker's items.", nameof(item));
    }

    private static byte RawArmorClass(int shown) => unchecked((byte)(ArmorClassOffset - shown));
}
