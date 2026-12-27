using ChampionsOfKrynn.Core.Exploration;
using ChampionsOfKrynn.Presentation.Exploration;
using ChampionsOfKrynn.Presentation.MainMenu;

namespace ChampionsOfKrynn.Presentation.Tests;

public sealed class LockedDoorMenuSessionTests
{
    [Fact]
    public void OnlyExitShowsNoMenu()
    {
        // explore.pas:ResolveMovement, lines 491-492: with menuText
        // ' Exit' ChangeBarrierImpassable runs and no menu is shown.
        var session = new LockedDoorMenuSession(new SharedHorizontalChoice());

        Assert.False(session.Begin(new(false, false, false), 2));
        Assert.False(session.IsActive);
        Assert.Equal(string.Empty, session.MenuText);
    }

    [Fact]
    public void MenuWithoutBashStartsAtPick()
    {
        var session = new LockedDoorMenuSession(new SharedHorizontalChoice());

        Assert.True(session.Begin(new(false, true, false), 2));

        Assert.Equal("Pick Exit", session.MenuText);
    }

    [Theory]
    // Lines 495-497: B, P and K run their action; E (Exit) and Escape end
    // the menu with nothing to do (menucore.pas, 272-276).
    [InlineData('B', DoorAction.Bash)]
    [InlineData('p', DoorAction.Pick)]
    [InlineData('K', DoorAction.Knock)]
    [InlineData('E', null)]
    [InlineData('\x1b', null)]
    public void KeysEndTheMenuWithTheirAction(char key, DoorAction? action)
    {
        var session = new LockedDoorMenuSession(new SharedHorizontalChoice());
        session.Begin(new(true, true, true), 2);

        var result = session.HandleKey(MenuKey.Character(key));

        Assert.True(result.Ended);
        Assert.Equal(action, result.Action);
        Assert.False(session.IsActive);
    }

    [Theory]
    // menucore.pas, lines 401-409: a letter not on the menu is ignored;
    // digits are not reinterpreted (reinterpret = False).
    [InlineData('B')]
    [InlineData('K')]
    [InlineData('X')]
    [InlineData('8')]
    // User decision of 2026-12-24 (MC-1): Space does nothing.
    [InlineData(' ')]
    public void KeysNotOnTheMenuAreIgnored(char key)
    {
        var session = new LockedDoorMenuSession(new SharedHorizontalChoice());
        session.Begin(new(false, true, false), 2);

        var result = session.HandleKey(MenuKey.Character(key));

        Assert.False(result.Ended);
        Assert.True(session.IsActive);
    }

    [Fact]
    public void EnterChoosesTheSharedHighlight()
    {
        // menucore.pas, lines 209-210 and 362-366: the highlight starts on
        // GDVars.horizontalChoice; Left/Right and 4/6 move it with wrap.
        var highlight = new SharedHorizontalChoice { Value = 1 };
        var session = new LockedDoorMenuSession(highlight);
        session.Begin(new(true, true, true), 2);
        Assert.Equal(1, session.Selection);

        session.HandleKey(MenuKey.Right);
        session.HandleKey(MenuKey.Character('6'));
        Assert.Equal(3, highlight.Value);
        session.HandleKey(MenuKey.Character('4'));
        var result = session.HandleKey(MenuKey.Enter);

        Assert.True(result.Ended);
        Assert.Equal(DoorAction.Knock, result.Action);
        Assert.Equal(2, highlight.Value);
    }

    [Fact]
    public void SharedHighlightPastTheMenuFallsBackToTheFirstOption()
    {
        var highlight = new SharedHorizontalChoice { Value = 6 };
        var session = new LockedDoorMenuSession(highlight);
        session.Begin(new(true, false, false), 3);

        Assert.Equal(DoorAction.Bash, session.HandleKey(MenuKey.Enter).Action);
    }

    [Theory]
    // User override of the source defect at explore.pas, lines 495-499:
    // no extended key runs a door action, including Down (scan 80, 'P')
    // and F8 (66, 'B').
    [InlineData(MenuScanCode.Down)]
    [InlineData((byte)66)]
    [InlineData(MenuScanCode.Up)]
    [InlineData(MenuScanCode.Home)]
    public void ExtendedKeysEndTheMenuWithNoAction(byte scanCode)
    {
        var session = new LockedDoorMenuSession(new SharedHorizontalChoice());
        session.Begin(new(true, true, true), 2);

        var result = session.HandleKey(MenuKey.Scan(scanCode));

        Assert.True(result.Ended);
        Assert.Null(result.Action);
    }

    // menucore.pas, lines 278-361: a word on row 24, after the query.
    [Theory]
    [InlineData(8, DoorAction.Bash)]
    [InlineData(13, DoorAction.Pick)]
    [InlineData(18, DoorAction.Knock)]
    [InlineData(24, null)]
    public void AClickOnAWordChoosesIt(int column, DoorAction? action)
    {
        var session = new LockedDoorMenuSession(new SharedHorizontalChoice());
        session.Begin(new(true, true, true), 2);

        Assert.Equal(new LockedDoorMenuResult(true, action), session.HandleClick(column, 24));
    }

    [Fact]
    public void AClickOnTheViewClosesTheMenuAndBlankScreenDoesNothing()
    {
        var session = new LockedDoorMenuSession(new SharedHorizontalChoice());
        session.Begin(new(true, true, true), 2);

        Assert.False(session.HandleClick(30, 10).Ended);
        // The arrow under this cell is Down, whose code is 'P': no door action.
        Assert.Equal(new LockedDoorMenuResult(true), session.HandleClick(8, 13));
    }
}
