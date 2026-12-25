using ModernGoldBox.Core.Combat;
using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Combat;

public sealed class CombatTerrainState
{
    private readonly List<CombatCloudNode> clouds = [];
    // The cells the clouds are painted on: the newest cloud shows until one goes, then the oldest (fxengine.pas:1113-1125,
    // DKK, repaints newest first).
    private readonly Dictionary<CombatPosition, CombatTerrainKind> cloudCells = [];
    private readonly List<CombatAcidPoolNode> acidPools = [];
    private readonly Dictionary<CombatPosition, CombatTerrainKind> baseOverrides = [];
    private readonly ICombatArenaMap? arenaMap;

    public CombatTerrainState(ICombatArenaMap? arenaMap = null)
    {
        this.arenaMap = arenaMap;
    }

    public IReadOnlyList<CombatCloudNode> Clouds => clouds;
    public IReadOnlyList<CombatAcidPoolNode> AcidPools => acidPools;

    public void ClearTransient()
    {
        clouds.Clear();
        cloudCells.Clear();
        acidPools.Clear();
        baseOverrides.Clear();
    }

    public CombatTerrainKind GetTerrain(CombatPosition position)
    {
        if (acidPools.Any(pool => pool.Position == position))
        {
            return CombatTerrainKind.AcidPool;
        }

        if (cloudCells.TryGetValue(position, out var cloud))
        {
            return cloud;
        }

        return GetGroundTerrain(position);
    }

    /// <summary>
    /// cbtmap.pas ResolveTerrain (DKK, 644-666): the cell as it lies under any spell cloud.
    /// </summary>
    public CombatTerrainKind GetGroundTerrain(CombatPosition position)
    {
        if (acidPools.Any(pool => pool.Position == position))
        {
            return CombatTerrainKind.AcidPool;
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
    /// cloud. Returns the ground the body covers, under any cloud.
    /// </summary>
    /// <remarks>
    /// SOURCE DEFECT (cbtmap.pas:558-559, magic.pas:1500-1502): a body under
    /// a cloud, downed inside one or covered by one cast later, lies on
    /// cloud terrain, not the corpse (31). ManualAimCursor
    /// (cbtacts.pas:1648-1653) and FindCureTarget (cbtacts.pas:1030-1037)
    /// find bodies only on corpse terrain, so the body cannot be aimed at
    /// or picked for a cure until the cloud goes and the corpse is written
    /// (fxengine.pas:1160-1166, DKK). Kept as in the source.
    /// </remarks>
    public CombatTerrainKind MarkCorpse(CombatPosition position)
    {
        var underlying = GetGroundTerrain(position);
        if (!cloudCells.ContainsKey(position))
        {
            baseOverrides[position] = CombatTerrainKind.Corpse;
        }

        // DECIDED (user, 2026-12-24, CM-5): DKK's rule (cbtmap.pas CreatureDowned, DKK 536-592): the ground beneath is
        // saved; CoK (cbtmap.pas:516-574) saves the cloud.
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
        clouds.FirstOrDefault(cloud => cloud.CoveredCells.Contains(position))?.Owner;

    /// <summary>
    /// magic.pas:SpellStinkingCloud (DKK, 1629-1690): a cloud of 4 cells (Stinking Cloud) or 9 (Cloudkill) around
    /// <paramref name="origin"/>, lasting a round per caster level. It covers the cells on the arena that pass
    /// <paramref name="isLiveCell"/> (terrain movement cost below 255).
    /// </summary>
    // DECIDED (user, 2026-12-24, MG-5): DKK's cloud record. CoK (magic.pas:1455-1503) ties the cloud to effect 40 on the
    // caster, so it ends with that effect, numbers a caster's clouds, and saves the terrain under each cell.
    public CombatCloudNode CreateCloud(
        CharacterId owner,
        CombatTerrainKind kind,
        CombatPosition origin,
        byte casterLevel,
        Func<CombatPosition, bool>? isLiveCell = null)
    {
        var node = new CombatCloudNode(owner, kind, origin, casterLevel);
        for (var index = 0; index < node.CellCount; index++)
        {
            var cell = node.Cell(index);
            if (!CombatCreatureGrid.IsOnArena(cell.X, cell.Y))
            {
                continue;
            }
            var position = new CombatPosition(cell.X, cell.Y);
            if (isLiveCell is not null && !isLiveCell(position))
            {
                continue;
            }
            node.Covered[index] = true;
            cloudCells[position] = kind;
        }

        clouds.Add(node);
        return node;
    }

    /// <summary>
    /// fxengine.pas CountDownAreaEffects (DKK, 1127-1183). A cell with a body gets the corpse back. True when a cloud went.
    /// </summary>
    public bool CountDownClouds(bool immediate, IReadOnlyCollection<CombatPosition>? corpsePositions = null)
    {
        var removed = CombatClouds.CountDown(clouds, immediate);
        if (removed.Count == 0)
        {
            return false;
        }

        foreach (var position in removed.SelectMany(cloud => cloud.CoveredCells))
        {
            cloudCells.Remove(position);
            if (corpsePositions?.Contains(position) == true)
            {
                baseOverrides[position] = CombatTerrainKind.Corpse;
            }
        }
        foreach (var cloud in clouds.AsEnumerable().Reverse())
        {
            foreach (var position in cloud.CoveredCells)
            {
                cloudCells[position] = cloud.Kind;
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

    private CombatTerrainKind FindUnderlyingTerrain(CombatPosition position) =>
        arenaMap?.GetTerrain(position) == CombatTerrainKind.Corpse
            ? CombatTerrainKind.Corpse
            : CombatTerrainKind.Normal;

}
