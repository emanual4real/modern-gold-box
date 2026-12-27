using ChampionsOfKrynn.Core.Exploration;
using ChampionsOfKrynn.Presentation.Exploration;
using ChampionsOfKrynn.Presentation.MainMenu;
using Krynn.Presentation;

namespace ChampionsOfKrynn.Presentation.Tests;

// explore.pas:MapMainMenu (lines 309-468).
public sealed class MapMainMenuSessionTests
{
    private readonly ExplorationMenuState state = new();
    private readonly SharedHorizontalChoice highlight = new();
    private bool okay = true;

    private MapMainMenuSession Create(bool overland = false)
    {
        var session = new MapMainMenuSession(state, highlight, () => okay);
        session.Begin(overland);
        return session;
    }

    [Fact]
    public void ThreeDCommandMenuIsShownWithExtendedModeZero()
    {
        var session = Create();

        Assert.Equal(
            ExplorationMenus.DungeonMenu,
            session.MenuText);
        Assert.False(session.InMovementMode);
    }

    [Fact]
    public void OverlandCommandMenuIsMoveEncamp()
    {
        var session = Create(overland: true);

        Assert.Equal(
            "Move Encamp",
            session.MenuText);
    }

    [Fact]
    public void OverlandWithWildOnZeroShowsNoMenuAndStepsAtOnce()
    {
        // explore.pas, lines 420 and 468: with wildOn = 0 the overland
        // branch is skipped and MapMainMenu returns its choice, which the
        // port defines as NONE (SOURCE DEFECT: uninitialized in the
        // source). GameLoop then runs vmRun and the step in the current
        // facing (eclvm.pas, lines 2124-2142).
        var session = new MapMainMenuSession(state, highlight, () => okay);

        var result = session.Begin(overland: true, wildernessOn: false);

        Assert.Equal(
            new MapMainMenuResult(MapMainMenuCommand.OverlandStep, Ended: true),
            result);
        Assert.False(session.IsActive);
        Assert.True(session.IsOverland);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void MenuIsShownInThreeDOrWithWildOnSet(
        bool overland,
        bool wildernessOn)
    {
        // Line 420 tests wildOn only in the overland interface; the 3D
        // branch (lines 326-418) ignores it.
        var session = new MapMainMenuSession(state, highlight, () => okay);

        Assert.Null(session.Begin(overland, wildernessOn));
        Assert.True(session.IsActive);
    }

    [Fact]
    public void MoveEntersTheExitMenuWithoutEndingTheMenu()
    {
        var session = Create();

        var result = session.HandleKey(MenuKey.Character('m'));

        Assert.Equal(MapMainMenuCommand.EnterMovement, result.Command);
        Assert.False(result.Ended);
        Assert.True(session.IsActive);
        Assert.True(state.HandlesMovementInput);
        Assert.Equal(ExplorationMenus.ExitMenu, session.MenuText);
    }

    [Fact]
    public void ExitReturnsToTheCommandMenuWithTheFirstOptionHighlighted()
    {
        var session = Create();
        session.HandleKey(MenuKey.Character('M'));
        // Another menu's highlight does not reach the map menu.
        highlight.Value = 4;

        var result = session.HandleKey(MenuKey.Enter);

        Assert.Equal(MapMainMenuCommand.ExitMovement, result.Command);
        Assert.False(result.Ended);
        Assert.False(state.HandlesMovementInput);
        Assert.Equal(ExplorationMenus.DungeonMenu, session.MenuText);
        Assert.Equal(0, session.Selection);
    }

    [Fact]
    public void ForwardStepEndsTheMenuAndKeepsExtendedMode()
    {
        var session = Create();
        session.HandleKey(MenuKey.Character('M'));

        var result = session.HandleKey(MenuKey.Up);

        Assert.Equal(
            new MapMainMenuResult(MapMainMenuCommand.MoveForward, true),
            result);
        Assert.False(session.IsActive);
        session.Begin(overland: false);
        Assert.Equal(ExplorationMenus.ExitMenu, session.MenuText);
    }

    [Fact]
    public void KeypadEightStepsForwardInTheExitMenu()
    {
        var session = Create();
        session.HandleKey(MenuKey.Character('M'));

        var result = session.HandleKey(MenuKey.Character('8'));

        Assert.Equal(MapMainMenuCommand.MoveForward, result.Command);
        Assert.True(result.Ended);
    }

    [Theory]
    [InlineData(MenuScanCode.Down, MapMainMenuCommand.TurnAround)]
    [InlineData(MenuScanCode.Left, MapMainMenuCommand.TurnLeft)]
    [InlineData(MenuScanCode.Right, MapMainMenuCommand.TurnRight)]
    public void TurnsDoNotEndTheMenu(byte scanCode, MapMainMenuCommand command)
    {
        var session = Create();
        session.HandleKey(MenuKey.Character('M'));

        var result = session.HandleKey(MenuKey.Scan(scanCode));

        Assert.Equal(new MapMainMenuResult(command), result);
        Assert.True(session.IsActive);
        Assert.True(state.HandlesMovementInput);
    }

    [Fact]
    public void OtherKeysInTheThreeDExitMenuDoNothing()
    {
        var session = Create();
        session.HandleKey(MenuKey.Character('M'));

        Assert.Equal(MapMainMenuCommand.None, session.HandleKey(MenuKey.Scan(MenuScanCode.Home)).Command);
        Assert.Equal(MapMainMenuCommand.None, session.HandleKey(MenuKey.Character('M')).Command);
        Assert.True(session.IsActive);
        Assert.True(state.HandlesMovementInput);
    }

    [Fact]
    public void ResetMovementModeShowsTheCommandMenu()
    {
        var session = Create();
        session.HandleKey(MenuKey.Character('M'));

        session.ResetMovementMode();

        Assert.Equal(ExplorationMenus.DungeonMenu, session.MenuText);
    }

    [Theory]
    [InlineData('A', MapMainMenuCommand.ToggleArea)]
    [InlineData('S', MapMainMenuCommand.ToggleSearch)]
    public void AreaAndSearchKeepTheMenuAndTheHighlight(
        char key,
        MapMainMenuCommand command)
    {
        var session = Create();

        var result = session.HandleKey(MenuKey.Character(key));

        Assert.Equal(new MapMainMenuResult(command), result);
        Assert.True(session.IsActive);
        Assert.Equal(key == 'A' ? 1 : 5, highlight.Value);
    }

    [Theory]
    [InlineData('C', MapMainMenuCommand.Cast)]
    [InlineData('V', MapMainMenuCommand.View)]
    public void CastAndViewResetTheHighlightAndKeepTheMenu(
        char key,
        MapMainMenuCommand command)
    {
        var session = Create();

        var result = session.HandleKey(MenuKey.Character(key));

        Assert.Equal(new MapMainMenuResult(command), result);
        Assert.True(session.IsActive);
        Assert.Equal(0, highlight.Value);
    }

    [Fact]
    public void CastIsRefusedWhenTheCurrentCharacterIsNotOkay()
    {
        okay = false;
        var session = Create();

        var result = session.HandleKey(MenuKey.Character('C'));

        Assert.Equal(MapMainMenuCommand.None, result.Command);
        Assert.Equal(2, highlight.Value);
        Assert.True(session.IsActive);
    }

    [Fact]
    public void EncampEndsTheMenuWithTheFirstOptionHighlighted()
    {
        var session = Create();

        var result = session.HandleKey(MenuKey.Character('e'));

        Assert.Equal(
            new MapMainMenuResult(MapMainMenuCommand.Encamp, true),
            result);
        Assert.Equal(0, highlight.Value);
        Assert.False(session.IsActive);
    }

    [Fact]
    public void LookEndsTheMenuAndKeepsTheHighlight()
    {
        var session = Create();

        var result = session.HandleKey(MenuKey.Character('L'));

        Assert.Equal(
            new MapMainMenuResult(MapMainMenuCommand.Look, true),
            result);
        Assert.Equal(6, highlight.Value);
    }

    [Fact]
    public void ArrowsMoveTheHighlightAndEnterChoosesIt()
    {
        var session = Create();

        session.HandleKey(MenuKey.Left);
        Assert.Equal(6, highlight.Value);
        session.HandleKey(MenuKey.Character('4'));
        session.HandleKey(MenuKey.Character('6'));
        session.HandleKey(MenuKey.Right);
        Assert.Equal(0, highlight.Value);
        session.HandleKey(MenuKey.Right);

        var result = session.HandleKey(MenuKey.Enter);

        Assert.Equal(MapMainMenuCommand.ToggleArea, result.Command);
    }

    [Fact]
    public void EscapeAndSpaceDoNothing()
    {
        var session = Create();

        Assert.Equal(new MapMainMenuResult(MapMainMenuCommand.None), session.HandleKey(MenuKey.Escape));
        Assert.Equal(new MapMainMenuResult(MapMainMenuCommand.None), session.HandleKey(MenuKey.Space));
        Assert.True(session.IsActive);
    }

    [Theory]
    [InlineData(MenuScanCode.Up, MapMainMenuCharacterStep.Previous)]
    [InlineData(MenuScanCode.Down, MapMainMenuCharacterStep.Next)]
    public void UpAndDownInTheCommandMenuSelectACharacter(
        byte scanCode,
        MapMainMenuCharacterStep step)
    {
        var session = Create();

        var result = session.HandleKey(MenuKey.Scan(scanCode));

        Assert.Equal(
            new MapMainMenuResult(MapMainMenuCommand.SelectCharacter, Character: step),
            result);
        Assert.True(session.IsActive);
    }

    // User decision of 2026-12-27: CoK explore.pas:370-374 takes these to the first member.
    [Theory]
    [InlineData(MenuScanCode.Home)]
    [InlineData(MenuScanCode.End)]
    [InlineData(MenuScanCode.PageUp)]
    [InlineData(MenuScanCode.PageDown)]
    public void OtherExtendedKeysInTheCommandMenuDoNothing(byte scanCode)
    {
        var session = Create();

        Assert.Equal(new MapMainMenuResult(MapMainMenuCommand.None), session.HandleKey(MenuKey.Scan(scanCode)));
        Assert.True(session.IsActive);
    }

    [Fact]
    public void KeypadEightInTheCommandMenuSelectsThePreviousCharacter()
    {
        var session = Create();

        Assert.Equal(
            MapMainMenuCharacterStep.Previous,
            session.HandleKey(MenuKey.Character('8')).Character);
        Assert.Null(session.HandleKey(MenuKey.Character('5')).Character);
    }

    // User decision of 2026-12-27: DKK's Escape, without its extra step overland.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EscapeLeavesTheExitMenu(bool overland)
    {
        var session = Create(overland);
        session.HandleKey(MenuKey.Character('M'));

        var result = session.HandleKey(MenuKey.Escape);

        Assert.Equal(new MapMainMenuResult(MapMainMenuCommand.ExitMovement), result);
        Assert.True(session.IsActive);
        Assert.False(state.HandlesMovementInput);
    }

    // User decision of 2026-12-27: the menu remembers its own word.
    [Fact]
    public void TheMenuComesBackOnItsOwnLastWord()
    {
        var session = Create();
        session.HandleKey(MenuKey.Character('V'));
        highlight.Value = 4;

        Assert.Equal(3, session.Selection);
    }

    // menucore.pas:571-621: a click on a word, and on the 3D view while the arrows' menu is up.
    [Fact]
    public void ClicksChooseAWordAndWalk()
    {
        var session = Create();

        Assert.Equal(MapMainMenuCommand.EnterMovement, session.HandleClick(0, 24).Command);
        Assert.Equal(MapMainMenuCommand.TurnLeft, session.HandleClick(3, 8).Command);
        Assert.Equal(MapMainMenuCommand.MoveForward, session.HandleClick(8, 3).Command);
    }

    [Fact]
    public void OverlandEncampEndsTheMenu()
    {
        var session = Create(overland: true);
        highlight.Value = 1;

        var result = session.HandleKey(MenuKey.Character('E'));

        Assert.Equal(
            new MapMainMenuResult(MapMainMenuCommand.Encamp, true),
            result);
        Assert.Equal(0, highlight.Value);
    }

    [Fact]
    public void OverlandCommandMenuIgnoresExtendedKeys()
    {
        var session = Create(overland: true);

        Assert.Equal(MapMainMenuCommand.None, session.HandleKey(MenuKey.Up).Command);
        Assert.True(session.IsActive);
    }

    [Theory]
    [InlineData(MenuScanCode.Up, OverlandFacing.North)]
    [InlineData(MenuScanCode.PageUp, OverlandFacing.NorthEast)]
    [InlineData(MenuScanCode.Right, OverlandFacing.East)]
    [InlineData(MenuScanCode.PageDown, OverlandFacing.SouthEast)]
    [InlineData(MenuScanCode.Down, OverlandFacing.South)]
    [InlineData(MenuScanCode.End, OverlandFacing.SouthWest)]
    [InlineData(MenuScanCode.Left, OverlandFacing.West)]
    [InlineData(MenuScanCode.Home, OverlandFacing.NorthWest)]
    public void OverlandExitMenuStepsInTheEightDirections(
        byte scanCode,
        OverlandFacing facing)
    {
        var session = Create(overland: true);
        session.HandleKey(MenuKey.Character('M'));

        var result = session.HandleKey(MenuKey.Scan(scanCode));

        Assert.Equal(
            new MapMainMenuResult(
                MapMainMenuCommand.OverlandStep,
                true,
                Facing: facing),
            result);
        Assert.True(state.HandlesMovementInput);
    }

    [Fact]
    public void OverlandExitMenuEndsOnAnyExtendedKeyWithoutAFacing()
    {
        var session = Create(overland: true);
        session.HandleKey(MenuKey.Character('M'));

        var result = session.HandleKey(MenuKey.Character('5'));

        Assert.Equal(
            new MapMainMenuResult(MapMainMenuCommand.OverlandStep, true),
            result);
    }

    [Fact]
    public void OverlandExitReturnsToMoveEncamp()
    {
        var session = Create(overland: true);
        session.HandleKey(MenuKey.Character('M'));

        var result = session.HandleKey(MenuKey.Character('e'));

        Assert.Equal(MapMainMenuCommand.ExitMovement, result.Command);
        Assert.Equal("Move Encamp", session.MenuText);
    }

    [Fact]
    public void KeysAfterTheMenuEndedAreRejected()
    {
        var session = Create();
        session.HandleKey(MenuKey.Character('L'));

        Assert.Throws<InvalidOperationException>(
            () => session.HandleKey(MenuKey.Enter));
    }
}
