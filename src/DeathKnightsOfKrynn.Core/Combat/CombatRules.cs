using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Items;

namespace DeathKnightsOfKrynn.Core.Combat;

/// <summary>What <see cref="CombatRules.AgingDeaths"/> found about one member: a warning, or a death from age with who saw it.</summary>
/// <param name="Creature">The member.</param>
/// <param name="Died">True when the member died of age (status Gone); false for a warning.</param>
/// <param name="Witnesses">How many members the source counted watching; 0 for none, 1 for the witness, more for many.</param>
/// <param name="Witness">The one witness when <paramref name="Witnesses"/> is 1 (the last counted otherwise).</param>
public sealed record AgeEvent(RoundCreature Creature, bool Died, int Witnesses, RoundCreature? Witness);

/// <summary>
/// combat.pas and cbtacts.pas (DKK): the small rules of the combat commands: AgingDeaths (combat.pas:123), MeleeAttack (551),
/// ClearTarget (591), the move menu's UndoMove (474) and VictoryCheat (cbtacts.pas:1890).
/// </summary>
// Unimplemented: the messages ("who is looking very old", the age-strain and last-breath windows, the witness line, "The Gods intervene!",
// "Not with that weapon") and the map redraws; the caller shows them from what is returned.
public static class CombatRules
{
    /// <summary>
    /// combat.pas:AgingDeaths: after a fight in which someone aged, a member (alive, on the party's roster) within 10 years of its race's age
    /// limit is warned and one past it dies of age (status Gone), with a witness line by how many members still stand.
    /// The limits: elves 1600, half-elves 325, dwarves 525, kender 199, humans 120.
    /// </summary>
    /// <param name="creatures">The combatants in party-list order.</param>
    /// <param name="isNotPcNpc">combat.notPcNpc = 1: a monster or ally that the roster does not hold.</param>
    /// <param name="kill">FxEngine.KillCreature(creature, Gone).</param>
    // SOURCE DEFECT: combat.pas:123-182 never zero `count`, the witness count: the Pascal starts from whatever the stack held and adds to
    // it across deaths. C# starts it at 0 (C# requires a value) and, as the source does, does not reset it between deaths.
    // PORT DEFECT: the source clears agePassFlag at the end (combat.pas:182); the caller (CombatLoop.AgePassPending) clears it.
    public static IReadOnlyList<AgeEvent> AgingDeaths(
        IReadOnlyList<RoundCreature> creatures, Func<RoundCreature, bool> isNotPcNpc, Action<RoundCreature, CreatureStatus> kill)
    {
        ArgumentNullException.ThrowIfNull(creatures);
        ArgumentNullException.ThrowIfNull(isNotPcNpc);
        ArgumentNullException.ThrowIfNull(kill);
        var events = new List<AgeEvent>();
        var count = 0;
        foreach (var current in creatures)
        {
            if ((sbyte)current.Character.Status >= (sbyte)CreatureStatus.Dead || isNotPcNpc(current))
            {
                continue;
            }

            int age = current.Character.Identity.Age;
            var (old, warning) = current.Character.Identity.Race switch
            {
                Race.QualinestiElf or Race.SilvanestiElf => (age > 1600, age > 1590),
                Race.HalfElf => (age > 325, age > 315),
                Race.MountainDwarf or Race.HillDwarf => (age > 525, age > 515),
                Race.Kender => (age > 199, age > 189),
                Race.Human => (age > 120, age > 110),
                _ => (false, false),
            };
            if (old)
            {
                warning = false;
            }

            if (warning)
            {
                events.Add(new AgeEvent(current, false, 0, null));
            }

            if (old)
            {
                kill(current, CreatureStatus.Gone);
                RoundCreature? witness = null;
                foreach (var other in creatures)
                {
                    if (other.Character.Enabled && other.Character.Status == CreatureStatus.Okay && other.Character.Combat.Side != 1)
                    {
                        count++;
                        witness = other;
                    }
                }

                events.Add(new AgeEvent(current, true, count, witness));
            }
        }

        return events;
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

        AttackResolver.NoteAttackDirection(attacker, foe);
        return attacks.MakeAttack(attacker, foe, false, null);
    }

    /// <summary>combat.pas:ClearTarget: puts the creature on quick fight and drops a target on its own side.</summary>
    public static void ClearTarget(RoundCreature creature)
    {
        ArgumentNullException.ThrowIfNull(creature);
        creature.Character = creature.Character with { Combat = creature.Character.Combat with { QuickFight = 1 } };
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
                creature.Character = creature.Character with { Enabled = false, Status = CreatureStatus.Dead };
                creature.IconSize = 0;
            }

            CombatAi.EndActions(creature);
        }

        return true;
    }
}
