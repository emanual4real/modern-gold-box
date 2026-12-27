using ModernGoldBox.Core;
using Krynn.Core.Combat;

namespace ChampionsOfKrynn.Core.Combat;

/// <summary>CoK's <see cref="CombatPosition"/> forms of the shared <see cref="CombatGeometry"/>.</summary>
public static class CombatPositionGeometry
{
    public static int ChebyshevDistance(CombatPosition first, CombatPosition second) =>
        CombatGeometry.ChebyshevDistance(first.X, first.Y, second.X, second.Y);

    public static GridDirection DirectionToward(CombatPosition from, CombatPosition to) =>
        CombatGeometry.DirectionToward(from.X, from.Y, to.X, to.Y);
}
