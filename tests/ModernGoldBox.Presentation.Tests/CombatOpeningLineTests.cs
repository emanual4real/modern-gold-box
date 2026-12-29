namespace ModernGoldBox.Presentation.Tests;

// CoK combatst.pas:CombatStart, line 831, and border.pas:DrawCombatFrame, line 196.
public sealed class CombatOpeningLineTests
{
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
