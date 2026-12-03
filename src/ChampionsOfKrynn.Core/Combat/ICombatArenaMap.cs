namespace ChampionsOfKrynn.Core.Combat;

public interface ICombatArenaMap
{
    int? GetMovementCost(CombatPosition position);
    int GetBlockingLevel(CombatPosition position);
    int GetClearance(CombatPosition position);
    bool IsStinkingCloud(CombatPosition position);
    CombatTerrainKind GetTerrain(CombatPosition position) => CombatTerrainKind.Normal;
    void SetTerrain(CombatPosition position, CombatTerrainKind terrain) { }
}
