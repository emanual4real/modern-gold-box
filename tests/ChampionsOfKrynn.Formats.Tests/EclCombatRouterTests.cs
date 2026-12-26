using Krynn.Core.Scripting;
using ChampionsOfKrynn.Formats.Scripting;

namespace ChampionsOfKrynn.Formats.Tests;

public sealed class EclCombatRouterTests
{
    // eclvm.pas:EclCombat, lines 920-937: with no monsters and no duel,
    // enterShop = 1 runs the shop, else enterTemple = 1 the temple, else
    // PostCombat; monsters or a duel run a fight. Only the value 1 counts.
    [Theory]
    [InlineData(false, false, 1, 0, EclCombatRoute.Shop)]
    [InlineData(false, false, 1, 1, EclCombatRoute.Shop)]
    [InlineData(false, false, 0, 1, EclCombatRoute.Temple)]
    [InlineData(false, false, 2, 1, EclCombatRoute.Temple)]
    [InlineData(false, false, 0, 0, EclCombatRoute.PostCombat)]
    [InlineData(false, false, 2, 2, EclCombatRoute.PostCombat)]
    [InlineData(true, false, 1, 1, EclCombatRoute.Fight)]
    [InlineData(false, true, 1, 1, EclCombatRoute.Fight)]
    [InlineData(true, true, 0, 0, EclCombatRoute.Fight)]
    public void RoutesAsTheSourceCombatOpcode(
        bool monsters,
        bool duel,
        ushort enterShop,
        ushort enterTemple,
        EclCombatRoute expected)
    {
        var encounter = new EclEncounterState();
        if (monsters)
        {
            encounter.LoadMonster(7, 1, 3);
        }
        encounter.SetDuel(duel);
        var memory = new GbvmMemory();
        memory.WriteWord(KrynnZone1Registers.EnterShop, enterShop);
        memory.WriteWord(KrynnZone1Registers.EnterTemple, enterTemple);

        Assert.Equal(expected, EclCombatRouter.Route(encounter, memory));
    }

    [Fact]
    public void ShopRegistersMatchTheZoneOneRecord()
    {
        // types.pas:zone1 record: enterTemple $5C4, enterShop $6D8,
        // priceLevel $6DA, words from zone1 at GBVM $7C00. The outpost
        // script (ECL1 #17) writes $7F6C, $7F6D and $7EE2.
        Assert.Equal(0x7EE2, KrynnZone1Registers.EnterTemple);
        Assert.Equal(0x7F6C, KrynnZone1Registers.EnterShop);
        Assert.Equal(0x7F6D, KrynnZone1Registers.PriceLevel);
    }
}
