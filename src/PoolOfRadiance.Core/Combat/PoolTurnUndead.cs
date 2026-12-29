using ModernGoldBox.Core;
using ModernGoldBox.Core.Combat;
using PoolOfRadiance.Core.Characters;

namespace PoolOfRadiance.Core.Combat;

/// <summary>Turning undead (OVL13.PAS:674-785, TurnUndead and SelectTurnUndeadTarget).</summary>
/// <remarks>
/// Only the table is shared with the Krynn games. Here the lowest rank goes first, the first failure ends the turn, and only
/// cleric levels count.
/// </remarks>
public static class PoolTurnUndead
{
    // OVL13.PAS:126-136.
    private const int CheckDie = 20, CountDie = 12, MaximumGivenBack = 6, RankCeiling = 13;

    /// <summary>The cleric level as a column of the table (OVL13.PAS:709-716).</summary>
    public static int Column(int clericLevel) => clericLevel switch
    {
        >= 1 and <= 8 => clericLevel,
        >= 9 and <= 13 => 9,
        _ => 10,
    };

    /// <summary>
    /// The enemy to try next: the lowest rank of undead not already made to flee, the first of equals. Null when there is
    /// none.
    /// </summary>
    public static CombatCreature? Select(IEnumerable<CombatCreature> enemies)
    {
        ArgumentNullException.ThrowIfNull(enemies);
        CombatCreature? selected = null;
        var lowest = RankCeiling;
        foreach (var enemy in enemies)
        {
            var rank = Rank(enemy);
            if (!enemy.Panicked && enemy.Character.InPlay && rank > 0 && rank < lowest)
            {
                lowest = rank;
                selected = enemy;
            }
        }

        return selected;
    }

    /// <summary>One turning: one d12 for how many it reaches and one d20 against the table.</summary>
    /// <param name="enemies">The enemies in sight, asked again for each target.</param>
    /// <param name="turn">The target runs.</param>
    /// <param name="destroy">The target is gone.</param>
    /// <returns>Whether any undead was affected.</returns>
    public static bool Resolve(
        int clericLevel, Func<IEnumerable<CombatCreature>> enemies, IRandom random,
        Action<CombatCreature> turn, Action<CombatCreature> destroy)
    {
        ArgumentNullException.ThrowIfNull(enemies);
        ArgumentNullException.ThrowIfNull(random);
        ArgumentNullException.ThrowIfNull(turn);
        ArgumentNullException.ThrowIfNull(destroy);
        var givenBack = MaximumGivenBack;
        var remaining = random.Next(1, CountDie);
        var roll = random.Next(1, CheckDie);
        var column = Column(clericLevel);
        var any = false;
        while (remaining > 0 && Select(enemies()) is { } target)
        {
            var needed = TurnUndeadTable.Default[Rank(target), column];
            if (roll < Math.Abs(needed))
            {
                break;
            }

            any = true;
            if (needed > 0)
            {
                target.Panicked = true;
                turn(target);
            }
            else
            {
                destroy(target);
            }

            givenBack = Math.Max(0, givenBack - 1);
            remaining--;

            // OVL13.PAS:743-744: a zero entry destroys without giving the reach back.
            if (remaining == 0 && givenBack > 0 && needed < 0)
            {
                remaining++;
            }
        }

        return any;
    }

    // A rank past the table's thirteen rows is never selected.
    private static int Rank(CombatCreature creature) => ((PoolCharacter)creature.Character).UndeadRank;
}
