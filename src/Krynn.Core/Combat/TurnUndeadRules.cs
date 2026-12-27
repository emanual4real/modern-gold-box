using Krynn.Core.Characters;
using Krynn.Core.Deities;
using Krynn.Core.Magic;
using ModernGoldBox.Core;
using ModernGoldBox.Core.Combat;

namespace Krynn.Core.Combat;

/// <summary>What turning undead needs from a fight.</summary>
public interface ITurnUndeadHost<TCreature>
    where TCreature : CombatCreature
{
    /// <summary>CharHlp.CountTargets(creature, 255): the enemies in sight, nearest first.</summary>
    IReadOnlyList<TCreature> EnemiesInSight();

    /// <summary>The creature's undead level, 0 or less for the living.</summary>
    int UndeadLevel(TCreature creature);

    /// <summary>The target runs from the fight.</summary>
    void Turn(TCreature target);

    /// <summary>The target is gone.</summary>
    void Destroy(TCreature target);
}

/// <summary>cbtacts.pas CombatTurnUndead and FindTurnUndeadTarget (DKK 681-770, CoK 676-759).</summary>
// DECIDED (user, 2026-12-24, CB-2, CB-3, CB-4, CB-14): DKK's rules for both games. CoK counts the cleric level alone, rolls 1d12 for the
// number affected before the d20 and whatever the result, and has a column for each level up to 13.
public static class TurnUndeadRules
{
    private const int HighestUndeadLevel = 13;
    private const int GuaranteedDestroyed = 6;

    /// <summary>combat.pas CombatMenu and combatai.pas TurnUndeadAi: a cleric, or a paladin above level 2.</summary>
    public static bool CanTurn(ICasterLevelSubject who)
    {
        ArgumentNullException.ThrowIfNull(who);
        return who.ClassLevel((int)CharacterClass.Cleric) > 0 || who.ClassLevel((int)CharacterClass.Paladin) > 2;
    }

    /// <summary>
    /// The column of the turning table: the cleric level, or the paladin level less 2 when higher; 2 more for a follower of Majere;
    /// 9 to 13 is column 9 and more is column 10; less the zone's offset.
    /// </summary>
    public static int Column(ICasterLevelSubject who, sbyte deity, int zoneOffset = 0)
    {
        ArgumentNullException.ThrowIfNull(who);
        var column = Math.Max(
            who.ClassLevel((int)CharacterClass.Cleric),
            who.ClassLevel((int)CharacterClass.Paladin) - 2);
        if (DeityRules.TurnsUndeadBetter(deity))
        {
            column += 2;
        }
        column = column switch
        {
            > 13 => 10,
            > 8 => 9,
            _ => column,
        };
        return Math.Max(0, column - zoneOffset);
    }

    /// <summary>
    /// The highest-level undead at or below <paramref name="levelCap"/> that is not already fleeing; the first of equals. The cap
    /// becomes the level found, or 0.
    /// </summary>
    public static TCreature? FindTarget<TCreature>(ITurnUndeadHost<TCreature> host, ref int levelCap)
        where TCreature : CombatCreature
    {
        ArgumentNullException.ThrowIfNull(host);
        TCreature? target = null;
        var best = 0;
        foreach (var candidate in host.EnemiesInSight())
        {
            var level = host.UndeadLevel(candidate);
            if (!candidate.Panicked && level > best && level <= levelCap)
            {
                best = level;
                target = candidate;
            }
        }
        levelCap = best;
        return target;
    }

    /// <summary>
    /// One d20 against the table, the highest undead first. A target the roll beats is turned, or destroyed on a zero or negative entry;
    /// one it fails lowers the level tried. The first target sets how many are affected: 1d6 + 6 on a negative entry, else 1d12.
    /// </summary>
    /// <returns>The roll, and whether any undead was affected.</returns>
    public static (int Roll, bool Any) Resolve<TCreature>(
        int column, TurnUndeadTable table, DiceRoller dice, ITurnUndeadHost<TCreature> host)
        where TCreature : CombatCreature
    {
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(dice);
        var roll = dice.Roll(1, 20);
        var levelCap = HighestUndeadLevel;
        var guaranteed = GuaranteedDestroyed;
        int? left = null;
        var any = false;
        while (left is not 0 && FindTarget(host, ref levelCap) is { } target)
        {
            var needed = table[host.UndeadLevel(target), column];
            left ??= needed < 0 ? dice.Roll(1, 6) + 6 : dice.Roll(1, 12);
            if (roll < Math.Abs(needed))
            {
                levelCap--;
                continue;
            }

            any = true;
            if (needed > 0)
            {
                host.Turn(target);
            }
            else
            {
                host.Destroy(target);
            }

            guaranteed = Math.Max(0, guaranteed - 1);
            left--;
            if (left == 0 && guaranteed > 0 && needed < 0)
            {
                left++;
            }
        }
        return (roll, any);
    }
}
