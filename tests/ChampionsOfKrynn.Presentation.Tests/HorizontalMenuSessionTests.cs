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
}
