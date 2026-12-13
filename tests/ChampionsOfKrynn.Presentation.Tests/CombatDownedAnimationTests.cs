using ChampionsOfKrynn.Presentation.Combat;

namespace ChampionsOfKrynn.Presentation.Tests;

public sealed class CombatDownedAnimationTests
{
    // cbtmap.pas CreatureDowned: nine Delay(10) frames, then PauseOnly
    // (textrend.pas:514-517, Delay(gameDelay * 100)); gameDelay is 0-9.
    [Theory]
    [InlineData(0, 0.09)]
    [InlineData(1, 0.19)]
    [InlineData(2, 0.29)]
    [InlineData(3, 0.39)]
    [InlineData(4, 0.49)]
    [InlineData(5, 0.59)]
    [InlineData(6, 0.69)]
    [InlineData(7, 0.79)]
    [InlineData(8, 0.89)]
    [InlineData(9, 0.99)]
    public void LastsNineFramesPlusPause(byte gameDelay, double expected)
    {
        Assert.Equal(
            expected,
            CombatDownedAnimation.Seconds(gameDelay),
            precision: 9);
    }

    // Frame f blits iconAnims[24, f mod 2]; frame 8 is held afterwards.
    [Fact]
    public void AlternatesThenHoldsLastFrame()
    {
        for (var frame = 0; frame < CombatDownedAnimation.FrameCount; frame++)
        {
            Assert.Equal(
                frame % 2,
                CombatDownedAnimation.Frame(
                    (frame + 0.5) * CombatDownedAnimation.FrameSeconds));
        }
        Assert.Equal(0, CombatDownedAnimation.Frame(0));
        Assert.Equal(0, CombatDownedAnimation.Frame(0.5));
    }
}
