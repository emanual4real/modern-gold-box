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
        if (encounter.CreatureCount != 0 || encounter.Duel)
        {
            return EclCombatRoute.Fight;
        }

        if (memory.ReadWord(KrynnZone1Registers.EnterShop) == 1)
        {
            return EclCombatRoute.Shop;
        }

        return memory.ReadWord(KrynnZone1Registers.EnterTemple) == 1
            ? EclCombatRoute.Temple
            : EclCombatRoute.PostCombat;
    }
}
