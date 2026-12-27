namespace Krynn.Core.Scripting;

/// <summary>
/// What the COMBAT opcode ($24) runs (eclvm.pas:EclCombat, CoK 920-952, DKK 965-978).
/// </summary>
public enum EclCombatRoute
{
    /// <summary>Monsters are loaded or a duel is set: run a fight.</summary>
    Fight,

    /// <summary>No monsters and the zone asks for the vault (Death Knights of Krynn only).</summary>
    Vault,

    /// <summary>No monsters and the zone asks for a shop.</summary>
    Shop,

    /// <summary>No monsters, no shop, and the zone asks for a temple.</summary>
    Temple,

    /// <summary>No monsters, vault, shop or temple: settle the encounter only.</summary>
    PostCombat,
}

/// <summary>The choice the COMBAT opcode makes, the same in the Krynn games apart from the vault.</summary>
public static class EclCombatRouting
{
    /// <summary>
    /// A fight when monsters are loaded or a duel is set; else the first of the vault, shop and temple the zone asks for (CoK has no
    /// vault here and passes false); else the settle step.
    /// </summary>
    public static EclCombatRoute Choose(bool monstersLoaded, bool duel, bool vault, bool shop, bool temple) =>
        monstersLoaded || duel ? EclCombatRoute.Fight
        : vault ? EclCombatRoute.Vault
        : shop ? EclCombatRoute.Shop
        : temple ? EclCombatRoute.Temple
        : EclCombatRoute.PostCombat;
}
