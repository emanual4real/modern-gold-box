using ChampionsOfKrynn.Presentation.Combat;

namespace ChampionsOfKrynn.Presentation.Tests;

// combatst.pas:CombatStart, lines 829-831; textrend.pas:PauseOnly,
// lines 514-517; border.pas:DrawCombatFrame, line 196.
public sealed class CombatStartTests
{
    [Theory]
    [InlineData(0, 0.0)]
    [InlineData(3, 0.3)]
    [InlineData(10, 1.0)]
    public void PauseLastsGameDelayTenthsOfASecond(
        byte gameDelay,
        double seconds)
    {
        Assert.Equal(seconds, CombatStartPause.Seconds(gameDelay), 9);
    }

    [Fact]
    public void PauseRunsOutAfterItsLength()
    {
        var pause = new CombatStartPause();
        pause.Begin(3);

        Assert.True(pause.Active);
        Assert.False(pause.Advance(0.2));
        Assert.True(pause.Active);
        Assert.True(pause.Advance(0.1));
        Assert.False(pause.Active);
        Assert.False(pause.Advance(1));
    }

    [Fact]
    public void AZeroGameDelayEndsOnTheFirstAdvance()
    {
        var pause = new CombatStartPause();
        pause.Begin(0);

        Assert.True(pause.Active);
        Assert.True(pause.Advance(0));
        Assert.False(pause.Active);
    }

    [Fact]
    public void ResetEndsThePause()
    {
        var pause = new CombatStartPause();
        pause.Begin(5);

        pause.Reset();

        Assert.False(pause.Active);
        Assert.False(pause.Advance(1));
    }

    [Fact]
    public void OpeningLineIsTheSourceTextInLightGreen()
    {
        Assert.Equal("A battle begins...", CombatOpeningLine.Text);
        Assert.Equal(10, CombatOpeningLine.Color);
    }

    [Fact]
    public void OpeningLineStaysUntilRowTwentyFourIsWritten()
    {
        var line = new CombatOpeningLine();
        Assert.False(line.Visible);

        line.Begin();
        Assert.True(line.Visible);

        line.Overwritten();
        Assert.False(line.Visible);
    }
}
