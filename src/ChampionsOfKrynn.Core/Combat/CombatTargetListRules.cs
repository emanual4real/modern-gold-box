using ModernGoldBox.Engine;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Combat;

public static class CombatTargetListRules
{
    public static IReadOnlyList<GridTargetEntry<CombatantState>> CountTargets(
        CombatantState attacker,
        IReadOnlyList<GridTargetEntry<CombatantState>> targets,
        CombatantState? preferred = null)
    {
        ArgumentNullException.ThrowIfNull(attacker);
        ArgumentNullException.ThrowIfNull(targets);
        var enemy = CombatTeamRules.Enemy(attacker.Side);
        var result = targets
            .Where(entry => entry.Target.Side == enemy)
            .ToList();
        if (attacker.Character.HasEffect(KnownEffectIds.Taunted) &&
            preferred is not null)
        {
            var index = result.FindIndex(
                entry => ReferenceEquals(
                    entry.Target,
                    preferred));
            if (index > 0)
            {
                (result[0], result[index]) =
                    (result[index], result[0]);
            }
        }

        return result;
    }

    public static int DistanceTo(
        IReadOnlyList<GridTargetEntry<CombatantState>> targets,
        CombatantState target)
    {
        ArgumentNullException.ThrowIfNull(targets);
        ArgumentNullException.ThrowIfNull(target);
        if (targets.Count == 0)
        {
            throw new InvalidOperationException(
                "A target list requires at least one entry.");
        }

        var entry = targets.FirstOrDefault(candidate =>
            ReferenceEquals(candidate.Target, target));
        return (entry?.DoubledDistance ??
            targets[^1].DoubledDistance) / 2;
    }
}
