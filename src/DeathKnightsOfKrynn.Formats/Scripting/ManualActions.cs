using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;

namespace DeathKnightsOfKrynn.Formats.Scripting;

/// <summary>What one arrow of the move menu did (combat.pas:MoveMenu, 450-540).</summary>
public enum MoveOutcome
{
    /// <summary>The creature stepped, or stays put because it was helpless or fell; <see cref="ManualActions.TurnOver"/> says whether its turn is over.</summary>
    Stepped,

    /// <summary>The step costs more than the movement left: the bottom line "cant go there".</summary>
    CantGoThere,

    /// <summary>The arrow points off the arena: the question "flee ?".</summary>
    AskFlee,

    /// <summary>A creature stands there: the move attacks it (<see cref="ManualActions.Foe"/>).</summary>
    Foe,
}

/// <summary>What an attack on a creature did (combat.pas:MeleeAttack, 543-560; cbtacts.pas:ConfirmAttackTarget).</summary>
public enum AttackOutcome
{
    /// <summary>The attack was made.</summary>
    Made,

    /// <summary>A ranged weapon that cannot be thrown: the bottom line "not with that weapon".</summary>
    NotWithWeapon,

    /// <summary>The target is an ally of the attacker: the question "attack ally? ".</summary>
    AskAttackAlly,
}

/// <summary>
/// What the player's turn does to the fight, with no screen: the choices of the combat menu (combat.pas:CombatMenu, 330-372), the move menu's
/// steps, the aim menu's targets and the attack itself, each from the source's routine of that name. The screen asks the player and calls these.
/// </summary>
// Unimplemented: Use, Cast, Turn, Yell, View and Speed of the combat menu; the aim menu's manual cursor (cbtacts.pas:1517-1663); the sweep
// attack (FightAiServices.SweepAttack); the attack-of-opportunity and missile animations (E3).
public sealed class ManualActions
{
    private const int NorthEast = 1;
    private const int Cell = 2;
    private readonly FightAiServices fight;
    private readonly CombatLoop loop;
    private readonly IReadOnlyList<RoundCreature> creatures;

    internal ManualActions(FightAiServices fight, CombatLoop loop, IReadOnlyList<RoundCreature> creatures)
    {
        this.fight = fight;
        this.loop = loop;
        this.creatures = creatures;
    }

    /// <summary>The creature a move bumped into (<see cref="MoveOutcome.Foe"/>).</summary>
    public RoundCreature? Foe { get; private set; }

    /// <summary>The creature's turn is over after the last action (MoveMenu's done).</summary>
    public bool TurnOver { get; private set; }

    /// <summary>
    /// combat.pas:CombatMenu (330-372): the indices of the commands the creature can use now, of "Move Aim Use Cast Turn Guard Quick Delay
    /// Bandage Yell View Speed End" (0 to 12).
    /// </summary>
    // Unimplemented: the anti-magic flag (zone0^.antiMagic) the Cast command also checks (FightAiServices.AntiMagic).
    public IReadOnlyList<int> CommandChoices(RoundCreature creature)
    {
        var character = creature.Character;
        var choices = new List<int>();
        if (creature.Movement > 0)
        {
            choices.Add(0);
        }
        choices.Add(1);
        if (character.Items.Count > 0)
        {
            choices.Add(2);
        }
        if (character.Spells is { } spells && spells.Memorized.Any(m => m.Spell > 0) && creature.CanCast && !fight.AntiMagic)
        {
            choices.Add(3);
        }
        if (character.Progression.ClassLevels[0] > 0 || character.Progression.ClassLevels[3] > 2)
        {
            if (creature.TurnAttempts < fight.UndeadCount)
            {
                choices.Add(4);
            }
        }
        if (!fight.HasRangedWeapon(creature) || fight.HasThrowableWeapon(creature))
        {
            choices.Add(5);
        }
        choices.Add(6);
        choices.Add(7);
        if (fight.Map.BandageDying(false))
        {
            choices.Add(8);
        }
        if (character.Identity.Race == Race.Kender && fight.Effects.State.YellTarget is null)
        {
            choices.Add(9);
        }
        choices.AddRange([10, 11, 12]);
        return choices;
    }

    /// <summary>
    /// The creature's place when a move menu opens, for <see cref="Undo"/> (combat.pas:MoveMenu, 478-486): its movement, facing and cell.
    /// </summary>
    public sealed record MoveStart(byte Movement, ModernGoldBox.Engine.GridDirection Facing, int X, int Y);

    public MoveStart BeginMove(RoundCreature creature) => new(creature.Movement, creature.Facing, creature.X, creature.Y);

    /// <summary>combat.pas:MoveMenu's UndoMove (469-477): the creature goes back to where the menu opened, with its movement and facing.</summary>
    public void Undo(RoundCreature creature, MoveStart start)
    {
        creature.Movement = start.Movement;
        creature.X = start.X;
        creature.Y = start.Y;
        creature.Facing = start.Facing;
        TurnOver = false;
    }

    /// <summary>
    /// combat.pas:MoveMenu (450-540), one arrow: the creature turns that way and, by what lies there, bumps a creature, asks to flee off the arena,
    /// is refused for the cost, or takes its attacks of opportunity and steps.
    /// </summary>
    public MoveOutcome Move(RoundCreature creature, int direction)
    {
        TurnOver = false;
        Foe = null;
        creature.Facing = (ModernGoldBox.Engine.GridDirection)direction;
        var probe = fight.Probe(creature, direction);
        if (probe.CreatureIndex > 0)
        {
            Foe = creatures[probe.CreatureIndex - 1];
            return MoveOutcome.Foe;
        }
        if (probe.Terrain == 0)
        {
            return MoveOutcome.AskFlee;
        }
        var terrain = CombatTerrainTable.Get(probe.Terrain);
        var cost = terrain.MovementCost == CombatTerrain.Impassable ? 255 : terrain.MovementCost * ((direction & 1) != 0 ? 3 : 2);
        if (cost > creature.Movement)
        {
            return MoveOutcome.CantGoThere;
        }
        fight.BeginStep(creature, direction, false);
        if (!creature.Character.Enabled)
        {
            TurnOver = CombatAi.EndActions(creature);
            return MoveOutcome.Stepped;
        }
        if (creature.Movement > 0)
        {
            fight.MoveCreature(creature);
        }
        if (!creature.Character.Enabled)
        {
            TurnOver = CombatAi.EndActions(creature);
        }
        fight.ConsiderTerrainEffectsAfterStep(creature);
        if (fight.IsHelpless(creature))
        {
            TurnOver = CombatAi.EndActions(creature);
        }
        return MoveOutcome.Stepped;
    }

    /// <summary>The end of the move menu (combat.pas:536): under 2 movement left counts as none.</summary>
    public static void EndMove(RoundCreature creature)
    {
        if (creature.Movement < 2)
        {
            creature.Movement = 0;
        }
    }

    /// <summary>cbtacts.pas:AttemptFlee, for the answer yes to "flee ?": the turn is over either way.</summary>
    public bool Flee(RoundCreature creature) => TurnOver = fight.AttemptFlee(creature);

    /// <summary>
    /// combat.pas:MeleeAttack (543-560): refused with a ranged weapon that cannot be thrown; an ally asks first (<paramref name="allyConfirmed"/>
    /// is the answer to that question); then the attack is made.
    /// </summary>
    public AttackOutcome MeleeAttack(RoundCreature attacker, RoundCreature foe, bool allyConfirmed)
    {
        TurnOver = false;
        if (fight.HasRangedWeapon(attacker) && !fight.HasThrowableWeapon(attacker))
        {
            return AttackOutcome.NotWithWeapon;
        }
        return Attack(attacker, foe, allyConfirmed, sweep: true);
    }

    /// <summary>cbtacts.pas:ConfirmAttackTarget (aim menu, attack mode): the attack on the chosen target.</summary>
    public AttackOutcome AimAttack(RoundCreature attacker, RoundCreature target, bool allyConfirmed) =>
        Attack(attacker, target, allyConfirmed, sweep: true);

    // cbtacts.pas:CheckAttackAlly (1382-): a creature of the other side, or any attack by a quick-fighting one, needs no question; an attack on
    // an ally records that the party attacked one. Then SweepAttack, else NoteAttackDirection and MakeAttack.
    private AttackOutcome Attack(RoundCreature attacker, RoundCreature foe, bool allyConfirmed, bool sweep)
    {
        var enemy = CharacterRules.EnemyTeam(foe.Character) == attacker.Character.Combat.Side;
        if (!enemy && attacker.Character.Combat.QuickFight == 0)
        {
            if (!allyConfirmed)
            {
                return AttackOutcome.AskAttackAlly;
            }
            fight.Effects.Combat.AttackedAlly = true;
        }
        attacker.Target = foe;
        if (sweep && fight.SweepAttack(attacker, foe))
        {
            TurnOver = true;
            return AttackOutcome.Made;
        }
        fight.NoteAttackDirection(attacker, foe);
        TurnOver = fight.MakeAttack(attacker, foe, false);
        return AttackOutcome.Made;
    }

    /// <summary>
    /// cbtacts.pas:CombatAimMenu's BuildAimTargets (1721-1745): the creatures the aimer may target, nearest first (the aimer itself is first at
    /// distance 0), and the index of its current target (0 when it has none).
    /// </summary>
    public (IReadOnlyList<RoundCreature> Targets, int Selected) AimTargets(RoundCreature creature)
    {
        var targets = fight.BuildTargetList(creature, 255).Where(candidate => fight.CanTarget(creature, candidate)).ToList();
        var selected = Math.Max(0, targets.FindIndex(candidate => ReferenceEquals(candidate, creature.Target)));
        return (targets, selected);
    }

    /// <summary>The weapon's range, or 1 (cbtacts.pas:1700-1707).</summary>
    public byte AimRange(RoundCreature creature)
    {
        var range = fight.WeaponRange(creature);
        return range is 0 or 255 ? (byte)1 : range;
    }

    /// <summary>The distance in whole squares from the creature to another (the aim menu's "range = ").</summary>
    public int Distance(RoundCreature creature, RoundCreature target) => fight.Distance(creature, target) / Cell;

    /// <summary>cbtacts.pas:AimTargetMenu (3): whether Target is offered: in range, and a ranged weapon that can fire.</summary>
    public bool CanAimAt(RoundCreature creature, RoundCreature target)
    {
        if (ReferenceEquals(creature, target) || AimRange(creature) < Distance(creature, target))
        {
            return false;
        }
        if (!fight.HasRangedWeapon(creature))
        {
            return true;
        }
        return fight.FindDamagingRangedWeapon(creature) && (fight.CountTargets(creature, 1) == 0 || fight.HasThrowableWeapon(creature));
    }

    /// <summary>The name of the readied weapon (equipped[0]), or null when there is none (charhlp.pas:CombatPrintCreatureInfo, 1633-).</summary>
    public string? WeaponName(RoundCreature creature) => fight.ReadiedWeapon(creature)?.Name;

    /// <summary>charhlp.pas:Guard (1455-1462): the creature's actions end and it guards.</summary>
    public bool Guard(RoundCreature creature) => TurnOver = CombatAi.Guard(creature, fight);

    /// <summary>charhlp.pas:EndActions.</summary>
    public bool End(RoundCreature creature) => TurnOver = CombatAi.EndActions(creature);

    /// <summary>charhlp.pas:BandageDying(True) and EndActions.</summary>
    public bool Bandage(RoundCreature creature)
    {
        fight.Map.BandageDying(true);
        return End(creature);
    }

    /// <summary>combat.pas:ClearTarget and the Quick command (368-374): the creature goes on quick-fight and its AI plays out the turn.</summary>
    public void Quick(RoundCreature creature)
    {
        SetQuickFight(creature);
        fight.Ai?.Control(creature);
        TurnOver = true;
    }

    /// <summary>combat.pas:ClearTarget (437-446): quick-fight on, and a target of its own side dropped.</summary>
    public static void SetQuickFight(RoundCreature creature)
    {
        creature.Character = creature.Character with { Combat = creature.Character.Combat with { QuickFight = 1 } };
        if (creature.Target is { } target && target.Character.Combat.Side == creature.Character.Combat.Side)
        {
            creature.Target = null;
        }
    }

    /// <summary>combat.pas:ManualControl, Delay (375-385).</summary>
    public void Delay(RoundCreature creature)
    {
        loop.DelayToEnd(creature);
        TurnOver = true;
    }

    /// <summary>combat.pas:ManualControl, the space bar (395-401): every player character stops quick-fighting.</summary>
    public void StopQuickFighting()
    {
        foreach (var creature in creatures.Where(c => c.Character.Identity.Npc < 128))
        {
            creature.Character = creature.Character with { Combat = creature.Character.Combat with { QuickFight = 0 } };
        }
    }
}
