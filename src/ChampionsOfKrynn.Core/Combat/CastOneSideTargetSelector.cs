using Krynn.Core.Combat;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Combat;

public sealed class CastOneSideTargetSelector
{
    public IReadOnlyList<Character?> Select(
        IReadOnlyList<Character> targets,
        SpellId spell,
        byte hostileSide,
        Func<Character, int>? adjacentEnemyCount = null)
    {
        ArgumentNullException.ThrowIfNull(targets);
        return targets
            .Select(target =>
                target.Runtime.Hostile == hostileSide &&
                (adjacentEnemyCount is null ||
                 spell.ChampionsNumber is not (1 or 105) ||
                 adjacentEnemyCount(target) == 0)
                    ? target
                    : null)
            .ToArray();
    }

    public IReadOnlyList<CombatantState?> Select(
        CombatSession session,
        IReadOnlyList<CombatantState> targets,
        SpellId spell,
        CombatSide side)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(targets);
        return targets
            .Select(target =>
                target.Side == side &&
                (spell.ChampionsNumber is not (1 or 105) ||
                 !targets.Any(enemy =>
                     enemy.Side != target.Side &&
                     enemy.IsInPlay &&
                     CombatPositionGeometry.ChebyshevDistance(
                         enemy.Position,
                         target.Position) <= 1))
                    ? target
                    : null)
            .ToArray();
    }
}
