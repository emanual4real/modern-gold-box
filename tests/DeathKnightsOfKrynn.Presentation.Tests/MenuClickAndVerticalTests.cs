using Krynn.Presentation;
using ModernGoldBox.Presentation.Menus;
using DeathKnightsOfKrynn.Core.Input;
using DeathKnightsOfKrynn.Presentation;
using ModernGoldBox.Presentation;

namespace DeathKnightsOfKrynn.Presentation.Tests;

public sealed class MenuClickAndVerticalTests
{
    private static CanvasText Text() => new(Enumerable.Repeat((byte)0xFF, CanvasText.GlyphCount * 8).ToArray());

    // menucore.pas:571-621: a click on the menu's row picks the word under the pointer.
    [Fact]
    public void AClickOnTheMenuRowAnswersWithTheWord()
    {
        var canvas = new IndexedCanvas(320, 200);
        var view = new HorizontalMenuView(Text(), new HorizontalMenu());
        view.Menu.EnableChoices(1);
        view.Open(canvas, "", "Move Area");

        var answer = view.PressClick(canvas, 5, 24, new MenuClickContext());

        Assert.Equal(new ClickAnswer(1, false, null, null), answer);
        Assert.False(view.IsOpen);
    }

    // DECIDED (user, 2026-12-24): the source (menucore.pas:608-610) makes any other click on a menu of several words Escape; here it does nothing
    // and the menu stays open.
    [Fact]
    public void AnyOtherClickDoesNothingWhenThereAreSeveralWords()
    {
        var canvas = new IndexedCanvas(320, 200);
        var view = new HorizontalMenuView(Text(), new HorizontalMenu());
        view.Menu.EnableChoices(1);
        view.Open(canvas, "", "Move Area");

        var answer = view.PressClick(canvas, 5, 10, new MenuClickContext());

        Assert.Null(answer);
        Assert.True(view.IsOpen);
    }

    // menucore.pas:232-263: a click on a member other than the current one selects it with the Up key; on the current one it accepts the word.
    [Fact]
    public void AClickOnThePartyPanelSelectsAMember()
    {
        var canvas = new IndexedCanvas(320, 200);
        var view = new HorizontalMenuView(Text(), new HorizontalMenu());
        view.Menu.EnableChoices(1);
        view.Open(canvas, "", "Move Area");
        var context = new MenuClickContext
        {
            Interface = InterfaceState.View3D,
            PartyPanel = (30, 38, 2, 7),
            PartyCount = 4,
            CurrentIndex = 0,
        };

        var answer = view.PressClick(canvas, 31, 4, context);

        Assert.Equal(new ClickAnswer(72, true, 2, null), answer);
    }

    // explore.pas:140-162 with menucore.pas:293-303: while the arrow keys' menu is up a click on the view is that cell's arrow.
    [Fact]
    public void AClickOnTheViewWalksWhenTheArrowKeysAreUp()
    {
        var canvas = new IndexedCanvas(320, 200);
        var text = Text();
        var menus = new ExplorationMenus(new HorizontalMenuView(text, new HorizontalMenu()));
        menus.Open(canvas);
        menus.PressKey(canvas, 'M', false, text);

        Assert.Equal(ExplorationCommand.MoveForward, menus.PressClick(canvas, 8, 3, text));
        Assert.Equal(ExplorationCommand.TurnLeft, menus.PressClick(canvas, 3, 8, text));
        Assert.Equal(ExplorationCommand.TurnRight, menus.PressClick(canvas, 13, 8, text));
        Assert.Equal(ExplorationCommand.TurnAround, menus.PressClick(canvas, 8, 13, text));
    }

    private static (VerticalMenuView View, IndexedCanvas Canvas, VerticalMenuResult? Opened) Vertical()
    {
        var canvas = new IndexedCanvas(320, 200);
        var menu = new HorizontalMenu();
        var bottom = new HorizontalMenuView(Text(), menu);
        var click = new MenuClickContext();
        var view = new VerticalMenuView(Text(), bottom, click);
        menu.EnableChoices(0);
        var opened = view.Open(
            canvas,
            "",
            "Pick",
            [new("one"), new("two"), new("three")],
            1,
            2,
            10,
            4,
            true,
            0,
            0,
            0,
            true);
        return (view, canvas, opened);
    }

    // menucore.pas:659-993: Down moves the cursor, Enter chooses the line with the horizontal word's ordinal.
    [Fact]
    public void DownThenEnterChoosesTheSecondLine()
    {
        var (view, canvas, opened) = Vertical();
        Assert.Null(opened);

        Assert.Null(view.PressKey(canvas, (char)80, true));
        var result = view.PressKey(canvas, '\r', false);

        Assert.Equal(new VerticalMenuResult(0, 1), result);
        Assert.False(view.IsOpen);
    }

    // menucore.pas:944-952: Exit answers Escape and no row.
    [Fact]
    public void ExitAnswersEscape()
    {
        var (view, canvas, _) = Vertical();

        var result = view.PressKey(canvas, 'E', false);

        Assert.Equal(new VerticalMenuResult(27, null), result);
    }

    // menucore.pas:968-989: a click on a line moves the cursor to it; a second click on it chooses it.
    [Fact]
    public void ClickingALineMovesThenChooses()
    {
        var (view, canvas, _) = Vertical();
        var context = new MenuClickContext { VerticalMenuLeft = 1, VerticalMenuRight = 10 };
        context.HotRows[0] = 2;
        context.HotRows[1] = 3;
        context.HotRows[2] = 4;

        Assert.Null(view.PressClick(canvas, 4, 3, context));
        Assert.Equal(1, view.Index);
        Assert.Equal(new VerticalMenuResult(0, 1), view.PressClick(canvas, 4, 3, context));
    }

    // menucore.pas:376-395 and 968-989: the list's columns and hot rows are the menu's own; a click from a host that builds a fresh context
    // (as the window does for each click) still lands on the line. Found 2026-12-23: the party menu ignored every click.
    [Fact]
    public void AClickOnALineWorksWithTheHostsOwnContext()
    {
        var (view, canvas, _) = Vertical();

        Assert.Null(view.PressClick(canvas, 4, 3, new MenuClickContext()));
        Assert.Equal(1, view.Index);
        Assert.Equal(new VerticalMenuResult(0, 1), view.PressClick(canvas, 4, 3, new MenuClickContext()));
    }

    // menucore.pas:659-670: with no rows the menu answers at once with 0 and no row.
    [Fact]
    public void AnEmptyListAnswersAtOnce()
    {
        var canvas = new IndexedCanvas(320, 200);
        var menu = new HorizontalMenu();
        var view = new VerticalMenuView(Text(), new HorizontalMenuView(Text(), menu), new MenuClickContext());

        var result = view.Open(canvas, "", "Pick", [], 1, 2, 10, 4, true, 0, 0, 0, true);

        Assert.Equal(new VerticalMenuResult(0, null), result);
    }
}
