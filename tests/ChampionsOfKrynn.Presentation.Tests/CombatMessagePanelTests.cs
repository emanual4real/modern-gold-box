using ChampionsOfKrynn.Presentation.Combat;

namespace ChampionsOfKrynn.Presentation.Tests;

public sealed class CombatMessagePanelTests
{
    [Theory]
    [InlineData(false, false, CombatMessagePanel.LightRed)]
    [InlineData(false, true, CombatMessagePanel.LightRed)]
    [InlineData(true, true, CombatMessagePanel.Yellow)]
    [InlineData(true, false, CombatMessagePanel.LightCyan)]
    public void NameColorFollowsDisplayCreatureName(
        bool inPlay,
        bool enemy,
        byte expected)
    {
        // charhlp.pas:1004-1018: LightRed when inPlay = 0, Yellow for the
        // enemy side in combat, else LightCyan.
        Assert.Equal(expected, CombatMessagePanel.NameColor(inPlay, enemy));
    }

    [Fact]
    public void PrintCreatureMessageClearsFromItsRowAndKeepsRowsAbove()
    {
        // charhlp.pas:973-994: ClearBox(23, row, 38, 21), the name on row
        // and DisplayMessageWindow(23, row + 1, 38, 21, LightGreen).
        var panel = new CombatMessagePanel();
        panel.PrintCreatureMessage(10, "Draconian", CombatMessagePanel.Yellow, "Attacks");
        panel.WriteName(12, "Goldmoon", CombatMessagePanel.LightCyan);
        panel.WriteWindow(13, 16, "and Misses");

        panel.PrintCreatureMessage(12, "Goldmoon", CombatMessagePanel.LightCyan, "lost a spell");

        Assert.Equal(
            [
                new CombatPanelLine(23, 10, CombatMessagePanel.Yellow, "Draconian"),
                new CombatPanelLine(23, 11, CombatMessagePanel.LightGreen, "Attacks"),
                new CombatPanelLine(23, 12, CombatMessagePanel.LightCyan, "Goldmoon"),
                new CombatPanelLine(23, 13, CombatMessagePanel.LightGreen, "lost a spell"),
            ],
            panel.Snapshot());
    }

    [Fact]
    public void WriteWindowWrapsToSixteenColumnsAndReturnsTheLastRow()
    {
        // cbtacts.pas:334-336: the result window is columns 23-38 (16
        // wide) from row 13, and the next row is curRow + 1.
        var panel = new CombatMessagePanel();

        var last = panel.WriteWindow(13, 16, "Hitting for 12 points of damage");

        Assert.Equal(14, last);
        Assert.Equal(
            [
                new CombatPanelLine(23, 13, CombatMessagePanel.LightGreen, "Hitting for 12"),
                new CombatPanelLine(23, 14, CombatMessagePanel.LightGreen, "points of damage"),
            ],
            panel.Snapshot());
        Assert.Equal(13, new CombatMessagePanel().WriteWindow(13, 16, string.Empty));
    }

    [Fact]
    public void ClearEmptiesRowsTenToTwentyOne()
    {
        // charhlp.pas:996-1002: ClearBox(23, 10, 38, 21) in combat.
        var panel = new CombatMessagePanel();
        panel.PrintCreatureMessage(10, "Draconian", CombatMessagePanel.Yellow, "Attacks");
        panel.WriteString(21, "and is Dying");

        panel.Clear();

        Assert.Empty(panel.Snapshot());
    }
}
