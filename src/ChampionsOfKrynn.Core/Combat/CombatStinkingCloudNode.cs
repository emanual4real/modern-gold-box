using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Combat;

public sealed record CombatStinkingCloudNode(
    CharacterId Owner,
    byte InstanceId,
    CombatPosition Origin,
    IReadOnlyDictionary<CombatPosition, CombatTerrainKind> UnderlyingTerrain)
{
    /// <summary>
    /// types.pas:214 TCloudNode.spent: 0 from SpellStinkingCloud's FillChar
    /// (magic.pas:1467); set to 1 by SpellDispelMagic when the cloud
    /// resists (magic.pas:1692), after which the dispel skips it
    /// (magic.pas:1678). Nothing clears it again.
    /// </summary>
    public bool Spent { get; set; }
}
