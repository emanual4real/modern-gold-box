using ModernGoldBox.Core.Combat;
using Xunit;

namespace ModernGoldBox.Core.Tests;

// DKK charhlp.pas:798-808; the user chose it for both games (CH-1 to CH-4, 2026-12-24).
public sealed class CombatMovementRulesTests
{
    [Theory]
    [InlineData(12, false, false, false, 12)]
    [InlineData(12, true, false, false, 24)]
    [InlineData(9, false, true, false, 4)]
    [InlineData(9, true, true, false, 9)] // doubled first, then halved: nothing is lost
    [InlineData(9, false, true, true, 8)] // halved first, then doubled
    [InlineData(12, true, false, true, 48)]
    [InlineData(200, true, false, false, 255)] // CH-2: the source's byte wraps to 144
    [InlineData(0, true, false, true, 0)]
    public void EffectsApplyInTheSourcesOrder(int loaded, bool hasted, bool slowed, bool boots, int expected) =>
        Assert.Equal(expected, CombatMovementRules.WithEffects((byte)loaded, hasted, slowed, boots));

    [Theory]
    [InlineData(12, CombatSide.Player, 0, 24)]
    [InlineData(12, CombatSide.Player, 3, 30)]
    [InlineData(12, CombatSide.Enemy, 3, 24)]
    [InlineData(12, CombatSide.Player, 253, 18)] // 253 is -3: the source's sum wraps to 9
    [InlineData(2, CombatSide.Player, 253, 0)]   // CH-2: stops at 0
    [InlineData(100, CombatSide.Enemy, 0, 200)]  // CH-2: CoK made a movement above 96 count as 1
    [InlineData(200, CombatSide.Enemy, 0, 255)]
    public void TheZoneModifierCountsForThePartyOnly(int movement, CombatSide side, int modifier, int expected) =>
        Assert.Equal(expected, CombatMovementRules.HalfSteps((byte)movement, side, (byte)modifier));
}
