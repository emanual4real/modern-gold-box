namespace ChampionsOfKrynn.Formats.Scripting;

/// <summary>
/// What the COMBAT opcode runs (eclvm.pas:EclCombat, lines 920-952).
/// </summary>
public enum EclCombatRoute
{
    /// <summary>Monsters are loaded or a duel is set: run a fight.</summary>
    Fight,

    /// <summary>No monsters and the zone asks for a shop.</summary>
    Shop,

    /// <summary>No monsters, no shop, and the zone asks for a temple.</summary>
    Temple,

    /// <summary>No monsters, shop or temple: settle the encounter only.</summary>
    PostCombat,
}
