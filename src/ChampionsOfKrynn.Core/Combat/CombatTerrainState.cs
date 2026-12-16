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

    /// <summary>
    /// cbtmap.pas:557-559: the corpse is written unless the cell holds a
    /// stinking cloud. Returns the terrain the body covered.
    /// </summary>
    /// <remarks>
    /// SOURCE DEFECT (cbtmap.pas:558-559, magic.pas:1500-1502): a body under
    /// a cloud, downed inside one or covered by one cast later, lies on
    /// cloud terrain (30), not the corpse (31). ManualAimCursor
    /// (cbtacts.pas:1648-1653) and FindCureTarget (cbtacts.pas:1030-1037)
    /// find bodies only on corpse terrain, so the body cannot be aimed at
    /// or picked for a cure until the cloud clears and EffClearStinkingCloud
    /// writes the corpse (effhndlr.pas:1165-1171). Kept as in the source.
    /// </remarks>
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

    /// <summary>
    /// magic.pas:1455-1503 SpellStinkingCloud's node: a cloud on the four
    /// cells from <paramref name="origin"/> (gdconsts.pas:578 cloudDirs:
    /// center, east, southeast, south). Only live cells (activeCells) are
    /// kept in <see cref="CombatStinkingCloudNode.UnderlyingTerrain"/>: on
    /// the arena (GetArenaContents gives terrain 0 off it, cbtmap.pas:
    /// 249-258) and, when <paramref name="isLiveCell"/> is given, passing
    /// it (terrainInfo movement cost below 255, magic.pas:1477-1480).
    /// Each cell saves the terrain the cell holds (magic.pas:1475-1499):
    /// under another cloud, the terrain that cloud saved
    /// (<see cref="FindUnderlyingCloudTerrain"/>); on a corpse, the
    /// terrain of the last body in <paramref name="downedBodies"/> on the
    /// cell, or the corpse when none lies there.
    /// </summary>
    public CombatStinkingCloudNode CreateStinkingCloud(
        CharacterId owner,
        byte instanceId,
        CombatPosition origin,
        IReadOnlyList<CombatDownedBody>? downedBodies = null,
        Func<CombatPosition, bool>? isLiveCell = null)
    {
        var underlying = new Dictionary<CombatPosition, CombatTerrainKind>();
        for (var index = 0; index < CloudOffsets.Length; index++)
        {
            var offset = CloudOffsets[index];
            var x = origin.X + offset.X;
            var y = origin.Y + offset.Y;
            if (!CombatCreatureGrid.IsOnArena(x, y))
            {
                continue;
            }
            var position = new CombatPosition(x, y);
            if (isLiveCell is not null && !isLiveCell(position))
            {
                continue;
            }
            // magic.pas:1475-1476: crIdx is the cell's terrain, overlays
            // included.
            var cellTerrain = GetTerrain(position);
            if (cellTerrain == CombatTerrainKind.StinkingCloud)
            {
                // magic.pas:1481-1492.
                underlying[position] = FindUnderlyingCloudTerrain(position);
            }
            else if (cellTerrain == CombatTerrainKind.Corpse)
            {
                // magic.pas:1493-1498: the terrain each body entry on the
                // cell recorded when it went down (cbtmap.pas:557,
                // combatst.pas:781). The loop has no break, so the last
                // entry wins; with none the cell keeps the corpse. A cloud
                // that clears after the body has gone puts that terrain
                // back (effhndlr.pas:1165-1173).
                // PORT DEFECT (shared, CombatSession.ClearBodiesAndRestoreCell):
                // the source keeps zeroed entries at cell (0,0) with
                // terrain 0 (cbtmap.pas:603); the port removes them, so a
                // corpse at (0,0) never reads a zeroed entry's terrain 0.
                underlying[position] = downedBodies?.LastOrDefault(body =>
                        body.Position == position)?.UnderlyingTerrain ??
                    CombatTerrainKind.Corpse;
            }
            else
            {
                underlying[position] = cellTerrain;
            }

            if (acidPools.Any(pool => pool.Position == position))
            {
                underlying[position] = CombatTerrainKind.AcidPool;
            }
        }

        var node = new CombatStinkingCloudNode(owner, instanceId, origin, underlying);
        clouds.Add(node);
        return node;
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
        // effhndlr.pas:1159-1174: only the node's live cells are restored.
        foreach (var position in node.UnderlyingTerrain.Keys)
        {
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

    /// <summary>
    /// magic.pas:1481-1492: the terrain another cloud saved for a live cell,
    /// other than a cloud. The scan does not stop, so the last matching
    /// node in the list wins; with none the cell keeps the cloud terrain,
    /// which the port's overlay reads as the base map beneath.
    /// </summary>
    private CombatTerrainKind FindUnderlyingCloudTerrain(CombatPosition position)
    {
        var found = CombatTerrainKind.Normal;
        foreach (var cloud in clouds)
        {
            if (cloud.UnderlyingTerrain.TryGetValue(position, out var terrain) &&
                terrain != CombatTerrainKind.StinkingCloud)
            {
                found = terrain;
            }
        }

        return found;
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
