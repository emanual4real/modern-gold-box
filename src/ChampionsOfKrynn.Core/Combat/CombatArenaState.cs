namespace ChampionsOfKrynn.Core.Combat;

/// <summary>
/// CoK's arena: the shared <see cref="CombatArenaGrid"/> read through <see cref="SourceCombatTerrainCatalog"/>, with the
/// <see cref="CombatPosition"/> reads CoK's combat uses.
/// </summary>
public sealed class CombatArenaState : CombatArenaGrid, ICombatArenaMap
{
    public const int SerializedLength = CellCount;

    private static readonly ChampionsCombatPolicy ChampionsPolicy = new();

    public CombatArenaState(byte terrainId = 23)
        : base(ChampionsPolicy, terrainId)
    {
    }

    public CombatArenaState(ReadOnlySpan<byte> terrainIds)
        : base(ChampionsPolicy, terrainIds)
    {
        foreach (var terrainId in terrainIds)
        {
            _ = ChampionsPolicy.GetTerrain(terrainId);
        }
    }

    public byte GetTerrainId(CombatPosition position) => TerrainId(position.X, position.Y);

    public void SetTerrainId(CombatPosition position, byte terrainId) => SetTerrain(position.X, position.Y, terrainId);

    public byte? GetSourceTerrainId(CombatPosition position) => GetTerrainId(position);

    public void SetSourceTerrainId(CombatPosition position, byte terrainId) => SetTerrainId(position, terrainId);

    public int? GetMovementCost(CombatPosition position) => MovementCost(position.X, position.Y);

    public int GetBlockingLevel(CombatPosition position) => Terrain(position.X, position.Y).Blocking;

    public int GetClearance(CombatPosition position) => Terrain(position.X, position.Y).Clearance;

    public bool IsStinkingCloud(CombatPosition position) => IsStinkingCloud(position.X, position.Y);

    public CombatTerrainKind GetTerrain(CombatPosition position)
    {
        var id = GetTerrainId(position);
        var special = Policy.SpecialTerrains;
        return id == special.AcidPool ? CombatTerrainKind.AcidPool
            : id == special.StinkingCloud ? CombatTerrainKind.StinkingCloud
            : id == special.Corpse ? CombatTerrainKind.Corpse
            : id == special.Cloudkill ? CombatTerrainKind.Cloudkill
            : CombatTerrainKind.Normal;
    }
}
