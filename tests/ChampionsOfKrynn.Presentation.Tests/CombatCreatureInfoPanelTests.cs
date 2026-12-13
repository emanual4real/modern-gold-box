using ChampionsOfKrynn.Presentation.Combat;

namespace ChampionsOfKrynn.Presentation.Tests;

/// <summary>
/// charhlp.pas:612-613: CombatPrintCreatureInfo prints only while
/// GDVars.panelDirty is set, and clears it.
/// </summary>
public sealed class CombatCreatureInfoPanelTests
{
    private static readonly CombatPanelLine[] First = [new(23, 1, 11, "Tanis")];
    private static readonly CombatPanelLine[] Second = [new(23, 1, 14, "Draconian")];

    [Fact]
    public void PrintsOnlyWhileDirtyAndClearsTheMark()
    {
        var panel = new CombatCreatureInfoPanel();

        Assert.False(panel.Print(First));
        Assert.Empty(panel.Lines);

        panel.MarkDirty();
        Assert.True(panel.Print(First));
        Assert.False(panel.Dirty);
        Assert.Equal(First, panel.Lines);

        // A print without panelDirty := 1 first (combatai.pas:895,
        // effhndlr.pas:1034) leaves the panel as it is.
        Assert.False(panel.Print(Second));
        Assert.Equal(First, panel.Lines);
    }

    // cbtacts.pas:1659: ClearBox when no creature is under the cursor.
    [Fact]
    public void ClearBoxEmptiesThePanel()
    {
        var panel = new CombatCreatureInfoPanel();
        panel.MarkDirty();
        panel.Print(First);

        panel.ClearBox();

        Assert.Empty(panel.Lines);
    }
}
