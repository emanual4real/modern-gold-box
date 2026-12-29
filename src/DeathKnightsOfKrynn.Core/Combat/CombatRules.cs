using ModernGoldBox.Core.Combat.Spells;
using ModernGoldBox.Core.Items;
using Krynn.Core.Combat;
using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Items;

namespace DeathKnightsOfKrynn.Core.Combat;

/// <summary>
/// combat.pas and cbtacts.pas (DKK): the small rules of the combat commands: AgingDeaths (combat.pas:123), MeleeAttack (551),
/// ClearTarget (591), the move menu's UndoMove (474) and VictoryCheat (cbtacts.pas:1890).
/// </summary>
// Unimplemented: the messages ("The Gods intervene!", "Not with that weapon") and the map redraws; the caller shows them from what is
// returned.
public static class CombatRules
{
    /// <summary>combat.pas:AgingDeaths over the fight's creatures; the rule both games share is <see cref="Krynn.Core.Combat.AgingDeaths"/>.</summary>
    /// <param name="creatures">The combatants in party-list order.</param>
    /// <param name="isNotPcNpc">combat.notPcNpc = 1: a monster or ally that the roster does not hold.</param>
    /// <param name="kill">FxEngine.KillCreature(creature, Gone).</param>
    // PORT DEFECT: the source clears agePassFlag at the end (combat.pas:182); the caller (CombatLoop) clears it.
    public static IReadOnlyList<AgeEvent<RoundCreature>> AgingDeaths(
        IReadOnlyList<RoundCreature> creatures, Func<RoundCreature, bool> isNotPcNpc, Action<RoundCreature, CreatureStatus> kill) =>
        WalkAgingDeaths(creatures, isNotPcNpc, kill).Where(found => !found.Collapsing).ToList();

    /// <summary><see cref="AgingDeaths"/> as it goes, each death happening between its two events (<see cref="Krynn.Core.Combat.AgingDeaths.Walk"/>).</summary>
    public static IEnumerable<AgeEvent<RoundCreature>> WalkAgingDeaths(
        IReadOnlyList<RoundCreature> creatures, Func<RoundCreature, bool> isNotPcNpc, Action<RoundCreature, CreatureStatus> kill)
    {
        ArgumentNullException.ThrowIfNull(isNotPcNpc);
        ArgumentNullException.ThrowIfNull(kill);
        return Krynn.Core.Combat.AgingDeaths.Walk(
            creatures,
            creature => !isNotPcNpc(creature),
            creature => creature.Character.Status,
            creature => (creature.Character.Identity.Race, (int)creature.Character.Identity.Age),
            creature => creature.Character.Enabled && creature.Character.Status == CreatureStatus.Okay && creature.Character.Combat.Side != 1,
            creature => kill(creature, CreatureStatus.Gone));
    }

    /// <summary>
    /// combat.pas:MeleeAttack: the move menu's attack on a creature in the way. A ranged weapon that cannot be thrown refuses it; an attack
    /// on an ally must be confirmed (CheckAttackAlly), which locks the target; a sweep is tried before a normal attack.
    /// </summary>
    /// <returns>Null when the attack was refused (the caller's "done" is left as it was); otherwise whether the attacker's actions are over.</returns>
    public static bool? MeleeAttack(
        RoundCreature attacker, RoundCreature foe, BaseItemTable table, CombatSpellActions spells, CombatSpecialActions special,
        AttackResolver attacks)
    {
        ArgumentNullException.ThrowIfNull(attacker);
        ArgumentNullException.ThrowIfNull(foe);
        if (RangedWeapons.HasRangedWeapon(attacker.Character, table) && !RangedWeapons.HasThrowableWeapon(attacker.Character, table))
        {
            return null;
        }

        if (!spells.CheckAttackAlly(attacker, foe))
        {
            return null;
        }

        attacker.Target = foe;
        if (special.SweepAttack(attacker, foe))
        {
            return true;
        }

        AttackFacing.Note(attacker, foe);
        return attacks.MakeAttack(attacker, foe, false, null);
    }

    /// <summary>combat.pas:ClearTarget: puts the creature on quick fight and drops a target on its own side.</summary>
    public static void ClearTarget(RoundCreature creature)
    {
        ArgumentNullException.ThrowIfNull(creature);
        creature.Character.Combat.QuickFight = 1;
        if (creature.Target is { } target && target.Character.Combat.Side == creature.Character.Combat.Side)
        {
            creature.Target = null;
        }
    }

    /// <summary>The creature's place before a move: combat.pas:MoveMenu's startMove, startFace and its cell.</summary>
    public readonly record struct MoveStart(byte Movement, ModernGoldBox.Core.GridDirection Facing, int X, int Y);

    /// <summary>The state to go back to if a move is undone.</summary>
    public static MoveStart BeginMove(RoundCreature creature)
    {
        ArgumentNullException.ThrowIfNull(creature);
        return new MoveStart(creature.Movement, creature.Facing, creature.X, creature.Y);
    }

    /// <summary>
    /// combat.pas:MoveMenu's UndoMove: puts the creature back where it started with its movement and facing.
    /// </summary>
    /// <returns>The source's `done`: true when the cell could not be taken again.</returns>
    public static bool UndoMove(RoundCreature creature, MoveStart start, CombatMap map)
    {
        ArgumentNullException.ThrowIfNull(creature);
        ArgumentNullException.ThrowIfNull(map);
        creature.Movement = start.Movement;
        var done = !map.IsValidCreatureLoc(creature, start.X, start.Y, false);
        creature.Facing = start.Facing;
        return done;
    }

    /// <summary>
    /// cbtacts.pas:VictoryCheat: the debug cheat of the second command-line argument. With the right password every enemy is made dead and
    /// off the map and every combatant's actions end, so the fight is won.
    /// </summary>
    /// <param name="passwordGiven">ParamStr(2) = GDVars.debugPassword.</param>
    // PORT DEFECT: cbtacts.pas:1890-1913 read the password from the command line and print "The Gods intervene!" and scroll the view; the
    // caller checks the password and shows the message.
    public static bool VictoryCheat(IReadOnlyList<RoundCreature> creatures, bool passwordGiven)
    {
        ArgumentNullException.ThrowIfNull(creatures);
        if (!passwordGiven)
        {
            return false;
        }

        foreach (var creature in creatures)
        {
            if (creature.Character.Combat.Side == 1)
            {
                creature.Character.Enabled = false;
                creature.Character.Status = CreatureStatus.Dead;
                creature.IconSize = 0;
            }

            CombatAi.EndActions(creature);
        }

        return true;
    }
}
