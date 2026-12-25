using ChampionsOfKrynn.Core.Characters;
using ModernGoldBox.Core.Combat;

namespace ChampionsOfKrynn.Core.Combat;

/// <summary>A Stinking Cloud or Cloud Kill on the arena (<see cref="CombatCloud"/>) and who cast it.</summary>
public sealed class CombatCloudNode(
    CharacterId owner,
    CombatTerrainKind kind,
    CombatPosition origin,
    byte casterLevel)
    : CombatCloud(origin.X, origin.Y, kind == CombatTerrainKind.Cloudkill ? 9 : 4, casterLevel)
{
    public CharacterId Owner => owner;

    public CombatTerrainKind Kind => kind;

    public CombatPosition Origin => origin;

    /// <summary>The cells the cloud reached, all on the arena.</summary>
    public IEnumerable<CombatPosition> CoveredCells => Enumerable.Range(0, CellCount)
        .Where(index => Covered[index])
        .Select(index => new CombatPosition(Cell(index).X, Cell(index).Y));

    /// <summary>
    /// types.pas:214 TCloudNode.spent: set by SpellDispelMagic when the cloud
    /// resists (magic.pas:1692), after which the dispel skips it
    /// (magic.pas:1678). Nothing clears it again.
    /// </summary>
    public bool Spent { get; set; }
}
