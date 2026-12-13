using ChampionsOfKrynn.Presentation.MainMenu;

namespace ChampionsOfKrynn.Presentation.Tests;

public sealed class HorizontalMenuSessionTests
{
    [Fact]
    public void ParsesRangesAndHotkeysFromMenuText()
    {
        var menu = new HorizontalMenuSession("Play Demo");

        Assert.Collection(
            menu.Options,
            option =>
            {
                Assert.Equal(0, option.Start);
                Assert.Equal(4, option.Length);
                Assert.Equal('P', option.Hotkey);
                Assert.Equal("Play", option.Text);
            },
            option =>
            {
                Assert.Equal(5, option.Start);
                Assert.Equal(4, option.Length);
                Assert.Equal('D', option.Hotkey);
                Assert.Equal("Demo", option.Text);
            });
    }

    [Fact]
    public void NavigationWrapsAndHotkeysSelect()
    {
        var menu = new HorizontalMenuSession("Yes No");

        menu.Move(-1);
        Assert.Equal(1, menu.Selection);
        menu.Move(1);
        Assert.Equal(0, menu.Selection);
        Assert.True(menu.TrySelect('n'));
        Assert.Equal(1, menu.Selection);
        Assert.Equal('N', menu.SelectedHotkey);
        Assert.False(menu.TrySelect('x'));
    }

    [Fact]
    public void DisplayColorsFollowDisplayOptionForEveryColumn()
    {
        // menucore.pas:DisplayOption, lines 190-195, with the combat
        // colors mCol LightGreen (10) and hlCol White (15)
        // (combat.pas:354).
        var menu = new HorizontalMenuSession("Move View Aim Done");
        menu.Select(1);

        for (var column = 0; column < menu.Text.Length; column++)
        {
            var expected = column is >= 5 and <= 8
                ? ((byte)0, (byte)15)
                : column is 0 or 10 or 14
                    ? ((byte)15, (byte)0)
                    : ((byte)10, (byte)0);
            Assert.Equal(expected, menu.ColorAt(column, 10, 15));
        }
    }

    [Theory]
    [InlineData('M', 0, 3)]
    [InlineData('E', 5, 10)]
    public void OverlandMenuDrawsWhiteHotkeysAndHighlight(
        char hotkey,
        int firstSelected,
        int lastSelected)
    {
        // explore.pas:MapMainMenu, line 424: 'Move Encamp' with mCol
        // LightGreen (10) and hlCol White (15); menucore.pas:
        // DisplayOption, lines 190-195. A menu letter selects its option
        // (lines 397-411).
        var menu = new HorizontalMenuSession("Move Encamp");

        Assert.True(menu.TrySelect(hotkey));
        Assert.Equal(hotkey, menu.SelectedHotkey);
        for (var column = 0; column < menu.Text.Length; column++)
        {
            var expected =
                column >= firstSelected && column <= lastSelected
                    ? ((byte)0, (byte)15)
                    : column is 0 or 5
                        ? ((byte)15, (byte)0)
                        : ((byte)10, (byte)0);
            Assert.Equal(expected, menu.ColorAt(column, 10, 15));
        }
    }

    [Fact]
    public void DisplayColorsDrawNoHighlightWithoutAHighlightColor()
    {
        // DisplayOption highlights only when hlCol <> 0 (line 190); the
        // hotkeys are then drawn in hlCol (line 192).
        var menu = new HorizontalMenuSession("Yes No");

        Assert.Equal(((byte)0, (byte)0), menu.ColorAt(0, 10, 0));
        Assert.Equal(((byte)10, (byte)0), menu.ColorAt(1, 10, 0));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => menu.ColorAt(menu.Text.Length, 10, 15));
    }
}
