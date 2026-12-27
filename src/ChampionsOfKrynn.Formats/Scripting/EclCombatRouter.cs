using Krynn.Core.Scripting;

namespace ChampionsOfKrynn.Formats.Scripting;

public static class EclCombatRouter
{
    /// <summary>
    /// Chooses what COMBAT runs, as eclvm.pas:EclCombat, lines 920-937:
    /// with no monsters loaded and no duel, a zone enterShop of 1 runs the
    /// shop, else an enterTemple of 1 runs the temple, else the encounter is
    /// settled; otherwise a fight runs. Only the value 1 requests a shop or
    /// temple.
    /// </summary>
    public static EclCombatRoute Route(
        EclEncounterState encounter,
        GbvmMemory memory)
    {
        ArgumentNullException.ThrowIfNull(encounter);
        ArgumentNullException.ThrowIfNull(memory);
        // The choice is shared (EclCombatRouting); CoK has no vault here.
        return EclCombatRouting.Choose(
            encounter.CreatureCount != 0,
            encounter.Duel,
            vault: false,
            shop: memory.ReadWord(KrynnZone1Registers.EnterShop) == 1,
            temple: memory.ReadWord(KrynnZone1Registers.EnterTemple) == 1);
    }
}
