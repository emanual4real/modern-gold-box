namespace ChampionsOfKrynn.Core.Combat;

/// <summary>CoK's combat data for the shared rules: its own terrain table and c_terr.pas (CoK) cloud and corpse numbers.</summary>
public sealed class ChampionsCombatPolicy : ICombatPolicy
{
    /// <summary>gdconsts.pas:488 terrainInfo: array[1..65].</summary>
    public int TerrainCount => 65;

    public CombatTerrain GetTerrain(byte terrainId) => SourceCombatTerrainCatalog.Get(terrainId);

    // c_terr.pas (CoK), lines 8-12: TERRAIN_ACID_POOL 29, TERRAIN_STINKING_CLOUD 30, TERRAIN_CORPSE 31; CoK has no cloudkill
    // cloud (its Cloudkill spell is empty in the source; decision MG-1 gives it DKK's code and EH-7 keeps the cloud DKK content).
    public CombatSpecialTerrains SpecialTerrains { get; } = new(StinkingCloud: 30, Corpse: 31, AcidPool: 29, Cloudkill: CloudkillTerrainId);

    /// <summary>Not a source terrain number: CoK's table ends at 65, and its Cloudkill is empty (decision MG-1).</summary>
    public const byte CloudkillTerrainId = 66;

    /// <summary>None: combatst.pas:741-744 has no demo rule.</summary>
    public int? DemoMonsterDistance => null;
}
