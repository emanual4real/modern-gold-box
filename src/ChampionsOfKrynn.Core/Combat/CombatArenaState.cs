namespace ChampionsOfKrynn.Core.Combat;

public sealed class CombatArenaState : ICombatArenaMap
{
    public const int Width = CombatPosition.MaximumX + 1;
    public const int Height = CombatPosition.MaximumY + 1;
    public const int SerializedLength = Width * Height;

    private readonly byte[] terrainIds;

    public CombatArenaState(byte terrainId = 23)
    {
        ValidateTerrainId(terrainId);
        terrainIds = new byte[SerializedLength];
        Array.Fill(terrainIds, terrainId);
    }

    public CombatArenaState(ReadOnlySpan<byte> terrainIds)
    {
        if (terrainIds.Length != SerializedLength)
        {
            throw new ArgumentException(
                $"Combat arena data must contain exactly {SerializedLength} terrain IDs.",
                nameof(terrainIds));
        }

        foreach (var terrainId in terrainIds)
        {
            ValidateTerrainId(terrainId);
        }

        this.terrainIds = terrainIds.ToArray();
    }

    public byte GetTerrainId(CombatPosition position) =>
        terrainIds[ToIndex(position)];

    public void SetTerrainId(
        CombatPosition position,
        byte terrainId)
    {
        ValidateTerrainId(terrainId);
        terrainIds[ToIndex(position)] = terrainId;
    }

    public byte? GetSourceTerrainId(CombatPosition position) =>
        GetTerrainId(position);

    public void SetSourceTerrainId(CombatPosition position, byte terrainId) =>
        SetTerrainId(position, terrainId);

    public byte[] ToByteArray() => [.. terrainIds];

    public int? GetMovementCost(CombatPosition position)
    {
        var cost = SourceCombatTerrainCatalog
            .Get(GetTerrainId(position))
            .MovementCost;
        return cost == byte.MaxValue ? null : cost;
    }

    public int GetBlockingLevel(CombatPosition position) =>
        SourceCombatTerrainCatalog
            .Get(GetTerrainId(position))
            .Blocking;

    public int GetClearance(CombatPosition position) =>
        SourceCombatTerrainCatalog
            .Get(GetTerrainId(position))
            .Clearance;

    public bool IsStinkingCloud(CombatPosition position) =>
        GetTerrainId(position) == 30;

    public CombatTerrainKind GetTerrain(CombatPosition position) =>
        GetTerrainId(position) switch
        {
            29 => CombatTerrainKind.AcidPool,
            30 => CombatTerrainKind.StinkingCloud,
            31 => CombatTerrainKind.Corpse,
            _ => CombatTerrainKind.Normal,
        };

    private static int ToIndex(CombatPosition position) =>
        checked(position.Y * Width + position.X);

    private static void ValidateTerrainId(byte terrainId) =>
        _ = SourceCombatTerrainCatalog.Get(terrainId);
}
