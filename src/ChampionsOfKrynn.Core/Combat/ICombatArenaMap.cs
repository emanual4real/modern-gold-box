namespace ChampionsOfKrynn.Core.Combat;

public interface ICombatArenaMap
{
    int? GetMovementCost(CombatPosition position);
    int GetBlockingLevel(CombatPosition position);
    int GetClearance(CombatPosition position);
    bool IsStinkingCloud(CombatPosition position);
    CombatTerrainKind GetTerrain(CombatPosition position) => CombatTerrainKind.Normal;
    void SetTerrain(CombatPosition position, CombatTerrainKind terrain) { }

    /// <summary>
    /// The source terrain index (1-65) stored in <c>arena^.cells</c> for the
    /// cell, or null when the map does not model raw terrain IDs.
    /// </summary>
    byte? GetSourceTerrainId(CombatPosition position) => null;

    /// <summary>
    /// Writes a source terrain index into the cell (<c>arena^.cells</c>);
    /// a map that does not model raw terrain IDs ignores it.
    /// </summary>
    void SetSourceTerrainId(CombatPosition position, byte terrainId) { }
}
