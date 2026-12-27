using Krynn.Core.Characters;
using Krynn.Core.Knights;
using Krynn.Core.Magic;
using ModernGoldBox.Core;
using ModernGoldBox.Core.Combat;

namespace Krynn.Core.Combat;

/// <summary>What leadership reads of a character, and the quick-fight flag it changes.</summary>
public interface ILeadershipSubject : ICasterLevelSubject
{
    bool IsOkay { get; }

    /// <summary>The npc byte is above $7F.</summary>
    bool IsNpc { get; }

    byte KnightOrder { get; }

    byte Charisma { get; }

    byte Intelligence { get; }

    /// <summary>The computer controls the character.</summary>
    bool QuickFight { get; set; }
}

/// <summary>cbtacts.pas UseLeadership and LeadershipRoll (DKK 2179-2246).</summary>
// DECIDED (user, 2026-12-24, CB-9): DKK's rule for both games; CoK's Knights have no leadership.
public static class KnightLeadership
{
    private const int BonusCharisma = 13;
    private const int LowestLedIntelligence = 4;

    /// <summary>d100 under the order's base (20, 40, 80) plus 5 for each point of Charisma above 13.</summary>
    // SOURCE DEFECT: cbtacts.pas:2193-2197 leave the base unset for an order outside 1 to 3; C# requires a value (0).
    public static bool Roll(ILeadershipSubject knight, DiceRoller dice)
    {
        ArgumentNullException.ThrowIfNull(knight);
        ArgumentNullException.ThrowIfNull(dice);
        var chance = KnightRules.LeadershipBase(knight.KnightOrder) + (Math.Max(0, knight.Charisma - BonusCharisma) * 5);
        return chance > dice.Roll(1, 100);
    }

    /// <summary>
    /// As a fight starts, the computer takes the monsters and the party's NPCs, and the player takes every other party member, so
    /// quick fight does not carry over from the last fight. Then each healthy knight of the party may lead each
    /// healthy NPC ally of Intelligence above 3, which gives the player control of it.
    /// </summary>
    /// <returns>The (leader, led) pairs; the screen announces the first.</returns>
    public static IReadOnlyList<(TCreature Leader, TCreature Led)> Use<TCreature>(
        IReadOnlyList<TCreature> creatures, DiceRoller dice)
        where TCreature : CombatCreature
    {
        ArgumentNullException.ThrowIfNull(creatures);
        foreach (var creature in creatures)
        {
            var subject = Subject(creature);
            subject.QuickFight = creature.Side != CombatSide.Player || subject.IsNpc;
        }

        var led = new List<(TCreature, TCreature)>();
        foreach (var leader in creatures.Where(IsLeader))
        {
            foreach (var ally in creatures)
            {
                var subject = Subject(ally);
                if (ally.Side == CombatSide.Player && subject.IsNpc && subject.QuickFight && subject.IsOkay &&
                    subject.Intelligence >= LowestLedIntelligence && Roll(Subject(leader), dice))
                {
                    subject.QuickFight = false;
                    led.Add((leader, ally));
                }
            }
        }
        return led;
    }

    private static bool IsLeader(CombatCreature creature) =>
        creature.Side == CombatSide.Player && Subject(creature) is { IsNpc: false, IsOkay: true } subject &&
        subject.ClassLevel((int)CharacterClass.Knight) > 0;

    private static ILeadershipSubject Subject(CombatCreature creature) =>
        (ILeadershipSubject)creature.Character;
}
