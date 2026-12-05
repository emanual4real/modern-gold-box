using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Combat;

public sealed class CombatTerrainState
{
    private static readonly (int X, int Y)[] CloudOffsets =
        [(0, 0), (1, 0), (1, 1), (0, 1)];

    private readonly List<CombatStinkingCloudNode> clouds = [];
    private readonly List<CombatAcidPoolNode> acidPools = [];
    private readonly ICombatArenaMap? arenaMap;

    public CombatTerrainState(ICombatArenaMap? arenaMap = null)
    {
        this.arenaMap = arenaMap;
    }

    public IReadOnlyList<CombatStinkingCloudNode> Clouds => clouds;
    public IReadOnlyList<CombatAcidPoolNode> AcidPools => acidPools;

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

        var baseTerrain = arenaMap?.GetTerrain(position) ??
            CombatTerrainKind.Normal;
        return baseTerrain == CombatTerrainKind.Normal &&
            arenaMap?.IsStinkingCloud(position) == true
                ? CombatTerrainKind.StinkingCloud
                : baseTerrain;
    }

    public bool IsStinkingCloud(CombatPosition position) =>
        GetTerrain(position) == CombatTerrainKind.StinkingCloud;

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

            arenaMap?.SetTerrain(position, CombatTerrainKind.StinkingCloud);
            if (acidPools.Any(pool => pool.Position == position))
            {
                arenaMap?.SetTerrain(position, CombatTerrainKind.AcidPool);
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
            var underlying = corpsePositions?.Contains(position) == true
                ? CombatTerrainKind.Corpse
                : node.UnderlyingTerrain.TryGetValue(position, out var terrain)
                    ? terrain
                    : CombatTerrainKind.Normal;
            arenaMap?.SetTerrain(position, underlying);
        }

        RedrawRemainingTerrain();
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
        arenaMap?.SetTerrain(position, CombatTerrainKind.AcidPool);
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
        arenaMap?.SetTerrain(node.Position, restored);
        RedrawRemainingTerrain();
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

    private void RedrawRemainingTerrain()
    {
        foreach (var cloud in clouds)
        {
            foreach (var position in cloud.UnderlyingTerrain.Keys)
            {
                arenaMap?.SetTerrain(position, CombatTerrainKind.StinkingCloud);
            }
        }

        foreach (var pool in acidPools)
        {
            arenaMap?.SetTerrain(pool.Position, CombatTerrainKind.AcidPool);
        }
    }
}
