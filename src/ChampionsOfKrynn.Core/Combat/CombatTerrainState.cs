using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Combat;

public sealed class CombatTerrainState
{
    private static readonly (int X, int Y)[] CloudOffsets =
        [(0, 0), (1, 0), (1, 1), (0, 1)];

    private readonly List<CombatStinkingCloudNode> clouds = [];
    private readonly List<CombatAcidPoolNode> acidPools = [];
    private readonly Dictionary<CombatPosition, CombatTerrainKind> baseOverrides = [];
    private readonly ICombatArenaMap? arenaMap;

    public CombatTerrainState(ICombatArenaMap? arenaMap = null)
    {
        this.arenaMap = arenaMap;
    }

    public IReadOnlyList<CombatStinkingCloudNode> Clouds => clouds;
    public IReadOnlyList<CombatAcidPoolNode> AcidPools => acidPools;

    public void ClearTransient()
    {
        clouds.Clear();
        acidPools.Clear();
        baseOverrides.Clear();
    }

    public CombatTerrainKind GetTerrain(CombatPosition position)
    {
        if (acidPools.Any(pool => pool.Position == position))
        {
            return CombatTerrainKind.AcidPool;
        }

        if (clouds.Any(cloud =>
                cloud.UnderlyingTerrain.ContainsKey(position)))
        {
            return CombatTerrainKind.StinkingCloud;
        }

        if (baseOverrides.TryGetValue(position, out var overrideTerrain))
        {
            return overrideTerrain;
        }

        var baseTerrain = arenaMap?.GetTerrain(position) ??
            CombatTerrainKind.Normal;
        return baseTerrain == CombatTerrainKind.Normal &&
            arenaMap?.IsStinkingCloud(position) == true
                ? CombatTerrainKind.StinkingCloud
                : baseTerrain;
    }

    public bool IsStinkingCloud(CombatPosition position) =>
        GetTerrain(position) == CombatTerrainKind.StinkingCloud;

    public CombatTerrainKind MarkCorpse(CombatPosition position)
    {
        var underlying = GetTerrain(position);
        if (underlying != CombatTerrainKind.StinkingCloud)
        {
            baseOverrides[position] = CombatTerrainKind.Corpse;
        }

        return underlying;
    }

    /// <summary>
    /// cbtmap.pas:611 <c>arena^.cells[y, x] := t</c>: writes a source
    /// terrain index into the cell. The corpse overlay is dropped, then set
    /// again for terrain 31, and the ID is written into the arena map, where
    /// 29 and 30 read back as an acid pool and a stinking cloud. A null ID
    /// (a map without raw IDs) only drops the corpse overlay.
    /// </summary>
    /// <remarks>
    /// PORT DEFECT: the source overwrites whatever the cell holds, including
    /// a live acid pool (29) or stinking cloud (30). The port keeps those as
    /// separate overlays, which still take precedence over the written
    /// terrain until they drain or clear.
    /// </remarks>
    public void WriteCellTerrain(CombatPosition position, byte? terrainId)
    {
        baseOverrides.Remove(position);
        if (terrainId == CorpseTerrainId)
        {
            baseOverrides[position] = CombatTerrainKind.Corpse;
        }
        if (terrainId is { } id)
        {
            arenaMap?.SetSourceTerrainId(position, id);
        }
    }

    private const byte CorpseTerrainId = 31;

    public CharacterId? FindCloudOwner(CombatPosition position) =>
        clouds.FirstOrDefault(cloud =>
            cloud.UnderlyingTerrain.ContainsKey(position))
            ?.Owner;

    public void CreateStinkingCloud(
        CharacterId owner,
        byte instanceId,
        CombatPosition origin,
        IReadOnlyCollection<CombatPosition>? corpsePositions = null)
    {
        var underlying = new Dictionary<CombatPosition, CombatTerrainKind>();
        for (var index = 0; index < CloudOffsets.Length; index++)
        {
            var offset = CloudOffsets[index];
            var position = new CombatPosition(origin.X + offset.X, origin.Y + offset.Y);
            if (corpsePositions?.Contains(position) == true)
            {
                underlying[position] = CombatTerrainKind.Corpse;
            }
            else
            {
                underlying[position] = arenaMap?.GetTerrain(position) ?? CombatTerrainKind.Normal;
                if (underlying[position] == CombatTerrainKind.StinkingCloud)
                {
                    underlying[position] = FindUnderlyingCloudTerrain(position);
                }
            }

            if (acidPools.Any(pool => pool.Position == position))
            {
                underlying[position] = CombatTerrainKind.AcidPool;
            }
        }

        clouds.Add(new(owner, instanceId, origin, underlying));
    }

    public bool ClearStinkingCloud(
        CharacterId owner,
        byte instanceId,
        IReadOnlyCollection<CombatPosition>? corpsePositions = null)
    {
        var node = clouds.FirstOrDefault(candidate =>
            candidate.Owner == owner && candidate.InstanceId == instanceId);
        if (node is null)
        {
            return false;
        }

        clouds.Remove(node);
        for (var index = 0; index < CloudOffsets.Length; index++)
        {
            var offset = CloudOffsets[index];
            var position = new CombatPosition(
                node.Origin.X + offset.X,
                node.Origin.Y + offset.Y);
            var restored = corpsePositions?.Contains(position) == true
                ? CombatTerrainKind.Corpse
                : node.UnderlyingTerrain.TryGetValue(position, out var terrain)
                    ? terrain
                    : CombatTerrainKind.Normal;
            if (restored == CombatTerrainKind.Corpse)
            {
                baseOverrides[position] = CombatTerrainKind.Corpse;
            }
        }
        return true;
    }

    public CombatAcidPoolNode? CreateAcidPool(
        CharacterId owner,
        byte instanceId,
        CombatPosition position,
        IReadOnlyCollection<CombatPosition>? corpsePositions = null)
    {
        var underlying = corpsePositions?.Contains(position) == true
            ? CombatTerrainKind.Corpse
            : FindUnderlyingTerrain(position);
        var node = new CombatAcidPoolNode(owner, instanceId, position, underlying);
        acidPools.Add(node);
        return node;
    }

    public bool DrainAcidPool(
        CharacterId owner,
        byte instanceId,
        IReadOnlyCollection<CombatPosition>? corpsePositions = null)
    {
        var node = acidPools.FirstOrDefault(candidate =>
            candidate.Owner == owner && candidate.InstanceId == instanceId);
        if (node is null)
        {
            return false;
        }

        acidPools.Remove(node);
        var restored = corpsePositions?.Contains(node.Position) == true
            ? CombatTerrainKind.Corpse
            : node.UnderlyingTerrain;
        if (restored == CombatTerrainKind.Corpse)
        {
            baseOverrides[node.Position] = CombatTerrainKind.Corpse;
        }
        return true;
    }

    private CombatTerrainKind FindUnderlyingCloudTerrain(CombatPosition position)
    {
        foreach (var cloud in clouds)
        {
            if (cloud.UnderlyingTerrain.TryGetValue(position, out var terrain) &&
                terrain != CombatTerrainKind.StinkingCloud)
            {
                return terrain;
            }
        }

        return CombatTerrainKind.Normal;
    }

    private CombatTerrainKind FindUnderlyingTerrain(CombatPosition position)
    {
        foreach (var cloud in clouds)
        {
            if (cloud.UnderlyingTerrain.TryGetValue(position, out var terrain) &&
                terrain != CombatTerrainKind.StinkingCloud)
            {
                return terrain;
            }
        }

        return arenaMap?.GetTerrain(position) switch
        {
            CombatTerrainKind.Corpse => CombatTerrainKind.Corpse,
            CombatTerrainKind.StinkingCloud => CombatTerrainKind.Normal,
            _ => CombatTerrainKind.Normal,
        };
    }

}
