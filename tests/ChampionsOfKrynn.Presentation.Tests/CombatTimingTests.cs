using ChampionsOfKrynn.Presentation.Combat;

namespace ChampionsOfKrynn.Presentation.Tests;

/// <summary>
/// The pause for a drawn computer step scales with the game speed
/// (user decision A5, 2026-12-20); the source has no delay there.
/// </summary>
public sealed class CombatTimingTests
{
    [Theory]
    [InlineData(0, 0.0)]
    [InlineData(4, 0.1)]
    [InlineData(9, 0.225)]
    public void ComputerStepPauseScalesWithGameSpeed(
        byte gameDelay,
        double expected) =>
        Assert.Equal(
            expected,
            CombatTiming.ComputerStepSeconds(gameDelay),
            precision: 6);

    [Fact]
    public void ASpeedPastNineIsHeldAtTheSlowestStep() =>
        Assert.Equal(
            CombatTiming.ComputerStepSeconds(9),
            CombatTiming.ComputerStepSeconds(200));
}
