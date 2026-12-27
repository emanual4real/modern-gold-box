using ModernGoldBox.Presentation.Menus;

namespace ModernGoldBox.Presentation.Tests.Menus;

public sealed class MenuClickRulesTests
{
    // gdconsts.pas:directionKeys 1611-1622, indexed [row, column] over 3..13.
    [Theory]
    [InlineData(3, 3, 72)]
    [InlineData(3, 4, 75)]
    [InlineData(13, 4, 77)]
    [InlineData(3, 13, 80)]
    public void AClickOnTheViewIsTheArrowOfItsCell(int column, int row, int key) =>
        Assert.Equal(key, MenuClickRules.ViewAreaKey(column, row));

    // menucore.pas:293-297: the view is clickable only while the arrow keys' menu is up, on cells 3..13 of the 3D view.
    [Fact]
    public void TheViewClicksNeedTheArrowKeysMenu()
    {
        var context = new MenuClickContext { Interface = InterfaceState.View3D };

        Assert.False(MenuClickRules.ViewAreaClick(context, 5, 5));
        context.ExtendedMode = true;
        Assert.True(MenuClickRules.ViewAreaClick(context, 5, 5));
        Assert.False(MenuClickRules.ViewAreaClick(context, 2, 5));
    }

    // menucore.pas:223-230.
    [Fact]
    public void ThePartyPanelIsClickableWhereAllowed()
    {
        var context = new MenuClickContext { Interface = InterfaceState.View3D, PartyPanel = (30, 38, 2, 7) };

        Assert.True(MenuClickRules.PartyClick(context, 31, 3));
        Assert.False(MenuClickRules.PartyClick(context, 31, 9));
        context.Interface = InterfaceState.InCombat;
        Assert.False(MenuClickRules.PartyClick(context, 31, 3));
        context.Interface = InterfaceState.Overland;
        context.WildernessOn = true;
        Assert.False(MenuClickRules.PartyClick(context, 31, 3));
    }

    // menucore.pas:270-291: three screen cells to an arena cell; the arrow from the origin toward the click.
    [Fact]
    public void AnArenaClickIsTheArrowTowardTheCell()
    {
        var context = new MenuClickContext { Interface = InterfaceState.InCombat, InMoveMenu = true };

        Assert.True(MenuClickRules.ArenaClick(context, 10, 10));
        Assert.False(MenuClickRules.ArenaClick(context, 22, 10));
        Assert.Equal(72, MenuClickRules.ArenaKey(10, 10, 30, 3));
    }

    // menucore.pas:351-374.
    [Theory]
    [InlineData(2, 1, true, 6)]
    [InlineData(40, 1, true, null)]
    [InlineData(32, 3, true, 7)]
    [InlineData(5, 10, true, 1)]
    [InlineData(5, 15, false, null)]
    public void TheModifyScreenFields(int column, int row, bool handled, int? field) =>
        Assert.Equal((handled, field), MenuClickRules.ModifyClick(column, row));

    // menucore.pas:382-395: a click on or below the first list line accepts the current line.
    [Fact]
    public void AClickOnTheListAcceptsTheCurrentLine()
    {
        var context = new MenuClickContext();
        context.HotRows[0] = 5;
        context.HotRows[1] = 6;

        Assert.True(MenuClickRules.HotspotClick(context, 6));
        Assert.False(MenuClickRules.HotspotClick(context, 4));
        Assert.True(MenuClickRules.VerticalMenuClicked(new MenuClickContext { VerticalMenuLeft = 2, VerticalMenuRight = 9 }, 5));
        Assert.False(MenuClickRules.VerticalMenuClicked(new MenuClickContext(), 5));
    }

    // menucore.pas:327-355: the word under the clicked column; the label's width is skipped; a two-row menu's second line adds the first's length.
    [Fact]
    public void AClickOnTheMenuRowPicksTheWord()
    {
        var menu = new HorizontalMenu();
        menu.EnableChoices(2);
        menu.Begin("Move Area Cast");

        Assert.Equal((byte?)1, menu.ClickWord(5, 24, 24, 0));
        Assert.True(menu.ClickChanged);
        Assert.Equal(2, menu.SelectedChoice);
        Assert.Equal((byte?)1, menu.ClickWord(6, 24, 24, 0));
        Assert.False(menu.ClickChanged);
        Assert.Null(menu.ClickWord(2, 24, 24, 5));
    }
}
