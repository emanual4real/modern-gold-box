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
        Assert.Null(session.CurrentMenu);
    }

    [Fact]
    public void MenuWithoutBashStartsWithASpace()
    {
        var session = new LockedDoorMenuSession(new SharedHorizontalChoice());

        Assert.True(session.Begin(new(false, true, false), 2));

        Assert.Equal(" Pick Exit", session.CurrentMenu!.Text);
        Assert.Equal(2, session.CurrentMenu.Options.Count);
    }

    [Theory]
    // Lines 495-497: B, P and K run their action; E (Exit), Escape and
    // Space end the menu with nothing to do (menucore.pas, 272-276, 400).
    [InlineData('B', DoorAction.Bash)]
    [InlineData('p', DoorAction.Pick)]
    [InlineData('K', DoorAction.Knock)]
    [InlineData('E', null)]
    [InlineData('\x1b', null)]
    [InlineData(' ', null)]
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
        Assert.Equal(1, session.CurrentMenu!.Selection);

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
    // SOURCE DEFECT (explore.pas, lines 495-499): an extended key's scan
    // code is the choice, so Down (80, 'P') runs Pick and F8 (66, 'B')
    // runs Bash even when they are not on the menu. Up (72) and Home (71)
    // end the menu with nothing to do.
    [InlineData(MenuScanCode.Down, DoorAction.Pick)]
    [InlineData((byte)66, DoorAction.Bash)]
    [InlineData(MenuScanCode.Up, null)]
    [InlineData(MenuScanCode.Home, null)]
    public void ExtendedKeysEndTheMenuWithTheirScanCodeAsTheChoice(
        byte scanCode,
        DoorAction? action)
    {
        var session = new LockedDoorMenuSession(new SharedHorizontalChoice());
        session.Begin(new(false, false, true), 2);

        var result = session.HandleKey(MenuKey.Scan(scanCode));

        Assert.True(result.Ended);
        Assert.Equal(action, result.Action);
    }
}
