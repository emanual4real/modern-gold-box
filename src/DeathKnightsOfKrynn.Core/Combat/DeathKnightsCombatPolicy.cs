namespace DeathKnightsOfKrynn.Core.Combat;

/// <summary>DKK's combat data for the shared rules: its own terrain table and c_terr.pas (DKK) cloud and corpse numbers.</summary>
public sealed class DeathKnightsCombatPolicy : ICombatPolicy
{
    public int TerrainCount => CombatTerrainTable.Count;

    public CombatTerrain GetTerrain(byte terrainId) => CombatTerrainTable.Get(terrainId);

    // c_terr.pas (DKK), lines 8-12: TERRAIN_CLOUDKILL 28, TERRAIN_STINKING_CLOUD 29, TERRAIN_CORPSE 31; DKK has no acid pool.
    public CombatSpecialTerrains SpecialTerrains { get; } = new(StinkingCloud: 29, Corpse: 31, AcidPool: null, Cloudkill: 28);

    // combatst.pas:705.
    public int? DemoMonsterDistance => 2;
}
