namespace ModernGoldBox.Core.Combat;

/// <summary>
/// The per-game data shared combat rules read: each game registers its own in <see cref="GameServices"/>
/// (shared-combat-plan.md, C0). There is no default, because no terrain table is right for every game. It grows slice by
/// slice: turn undead columns and race age limits arrive with the slices that move those rules (C0 Q2).
/// </summary>
public interface ICombatPolicy
{
    /// <summary>How many entries the terrain table has; cells hold 1 to this number.</summary>
    int TerrainCount { get; }

    /// <summary>Terrain 1 to <see cref="TerrainCount"/>, as the arena cells hold it.</summary>
    CombatTerrain GetTerrain(byte terrainId);

    /// <summary>The terrain numbers of the clouds and the corpse, which the terrain probe and the downed rules test.</summary>
    CombatSpecialTerrains SpecialTerrains { get; }

    /// <summary>
    /// How far ahead a demo fight's monsters start, in map cells; null when a demo uses the distance the script asked for
    /// (decision CS-4: per game).
    /// </summary>
    int? DemoMonsterDistance { get; }
}

/// <summary>
/// The terrain numbers the probe and the downed rules treat specially (c_terr.pas in each game). Decision CM-4: the probe
/// knows every cloud a game has, so a game without one leaves it null.
/// </summary>
/// <param name="StinkingCloud">TERRAIN_STINKING_CLOUD.</param>
/// <param name="Corpse">TERRAIN_CORPSE: the cell a body lies on.</param>
/// <param name="AcidPool">TERRAIN_ACID_POOL, or null when the game has none.</param>
/// <param name="Cloudkill">TERRAIN_CLOUDKILL, or null when the game has none.</param>
public readonly record struct CombatSpecialTerrains(byte StinkingCloud, byte Corpse, byte? AcidPool, byte? Cloudkill);
