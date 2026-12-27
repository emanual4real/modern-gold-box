using Krynn.Core.Scripting;

namespace Krynn.Core.Tests;

// Expectations come from eclvm.pas:EclCombat (CoK 920-952, DKK 965-978).
public sealed class EclCombatRoutingTests
{
    [Theory]
    [InlineData(true, false, true, true, true, EclCombatRoute.Fight)]
    [InlineData(false, true, true, true, true, EclCombatRoute.Fight)]
    [InlineData(false, false, true, true, true, EclCombatRoute.Vault)]
    [InlineData(false, false, false, true, true, EclCombatRoute.Shop)]
    [InlineData(false, false, false, false, true, EclCombatRoute.Temple)]
    [InlineData(false, false, false, false, false, EclCombatRoute.PostCombat)]
    public void TheFirstThingAskedForRuns(
        bool monsters, bool duel, bool vault, bool shop, bool temple, EclCombatRoute expected) =>
        Assert.Equal(expected, EclCombatRouting.Choose(monsters, duel, vault, shop, temple));
}
