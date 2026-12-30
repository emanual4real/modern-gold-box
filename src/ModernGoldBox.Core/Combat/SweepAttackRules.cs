namespace ModernGoldBox.Core.Combat;

/// <summary>
/// The sweep on level-0 enemies: CoK and DKK cbtacts.pas:SweepAttack (DKK 611) and Pool of Radiance's OVL13.PAS:595-645,
/// SweepEnemies.
/// </summary>
public static class SweepAttackRules
{
    /// <summary>
    /// Against an adjacent level-0 enemy, when the attacker's sweep budget exceeds its attacks left and more level-0 enemies
    /// stand next to it than it has attacks left, it makes one attack on each of up to its budget of them, the chosen foe
    /// first. True when it swept.
    /// </summary>
    /// <param name="level">A creature's highest level.</param>
    /// <param name="announce">Shows "sweeps", before the first attack.</param>
    /// <param name="attack">One attack on the target.</param>
    public static bool TrySweep<TCreature>(
        TCreature attacker, TCreature foe, TargetFinder<TCreature> finder, Func<TCreature, int> level, Action announce,
        Action<TCreature> attack)
        where TCreature : CombatCreature
    {
        ArgumentNullException.ThrowIfNull(attacker);
        ArgumentNullException.ThrowIfNull(foe);
        ArgumentNullException.ThrowIfNull(finder);
        ArgumentNullException.ThrowIfNull(level);
        ArgumentNullException.ThrowIfNull(announce);
        ArgumentNullException.ThrowIfNull(attack);
        if (attacker.AttacksLeft1 >= attacker.SweepTargets || level(foe) != 0 || finder.Distance(attacker, foe) != 1)
        {
            return false;
        }

        var count = finder.CountTargets(attacker, 1, false);
        var list = finder.TargetIndices.ToList();
        var sourceIndex = 0;
        var available = 0;
        for (var index = 0; index < count; index++)
        {
            if (ReferenceEquals(list[index], foe))
            {
                sourceIndex = index;
            }

            if (level(list[index]!) == 0)
            {
                available++;
            }
        }

        if (available <= attacker.AttacksLeft1)
        {
            return false;
        }

        available = Math.Min(available, attacker.SweepTargets);
        announce();
        if (!ReferenceEquals(list[0], foe))
        {
            list[sourceIndex] = list[0];
            list[0] = foe;
        }

        for (var index = 0; index < count; index++)
        {
            if (available > 0 && level(list[index]!) == 0)
            {
                var target = list[index]!;
                AttackFacing.Note(attacker, target);
                attacker.AttacksLeft1 = 1;
                attack(target);
                available--;
            }
        }

        return true;
    }
}
