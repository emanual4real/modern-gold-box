using ChampionsOfKrynn.Presentation.MainMenu;

namespace ChampionsOfKrynn.Presentation.Tests;

public sealed class VerticalMenuSessionTests
{
    [Fact]
    public void NavigationKeepsSelectionOnVisiblePage()
    {
        var menu = new VerticalMenuSession(
        [
            "One",
            "Two",
            "Three",
            "Four",
            "Five",
        ],
            pageSize: 3);

        menu.Move(3);

        Assert.Equal(3, menu.Selection);
        Assert.Equal(1, menu.FirstVisible);
        Assert.Equal(["Two", "Three", "Four"],
            menu.VisibleOptions);
    }

    [Fact]
    public void PageHotkeysMovePages()
    {
        var menu = new VerticalMenuSession(
        [
            "One",
            "Two",
            "Three",
            "Four",
            "Five",
        ],
            pageSize: 3);

        Assert.True(menu.TryHotkey('N'));
        Assert.Equal(3, menu.FirstVisible);
        Assert.Equal(3, menu.Selection);
        Assert.True(menu.TryHotkey('P'));
        Assert.Equal(0, menu.FirstVisible);
        Assert.False(menu.TryHotkey('P'));
    }
}
