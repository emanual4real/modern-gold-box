using Krynn.Core.Combat;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Combat;

public static class CombatSweepRules
{
    public static IReadOnlyList<CombatantState> SelectTargets(
        CombatantState attacker,
        CombatantState defender,
        IReadOnlyList<GridTargetEntry<CombatantState>> adjacentTargets)
    {
        ArgumentNullException.ThrowIfNull(attacker);
        ArgumentNullException.ThrowIfNull(defender);
        ArgumentNullException.ThrowIfNull(adjacentTargets);
        var attacks = attacker.GetAttacksRemaining(1);
        if (attacks >= attacker.SweepTargets ||
            defender.Character.Progression.HighestLevel != 0)
        {
            return [];
        }

        var ordered = adjacentTargets
            .Select(entry => entry.Target)
            .ToList();
        var defenderIndex = ordered.FindIndex(
            target => ReferenceEquals(target, defender));
        // cbtacts.pas:621: CalcDistance must be 1.
        if (defenderIndex >= 0 &&
            adjacentTargets[defenderIndex].DoubledDistance / 2 != 1)
        {
            return [];
        }

        if (defenderIndex < 0)
        {
            // SOURCE DEFECT: cbtacts.pas:623-633 sets defenderPos only when
            // the defender is among the adjacent enemies; for an ally the
            // later swap (lines 637-640) reads an uninitialized index.
            // The port does not sweep then, an inference.
            return [];
        }

        var levelZeroCount = ordered.Count(
            target => target.Character.Progression.HighestLevel == 0);
        if (levelZeroCount <= attacks)
        {
            return [];
        }

        if (defenderIndex > 0)
        {
            (ordered[0], ordered[defenderIndex]) =
                (ordered[defenderIndex], ordered[0]);
        }

        var count = Math.Min(levelZeroCount, attacker.SweepTargets);
        return ordered
            .Where(target =>
                target.Character.Progression.HighestLevel == 0)
            .Take(count)
            .ToArray();
    }
}
