using ChampionsOfKrynn.Core.Exploration;
using ChampionsOfKrynn.Presentation.Exploration;
using ChampionsOfKrynn.Presentation.MainMenu;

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
            MapMainMenuSession.CommandMenuText,
            session.CurrentMenu.Text);
        Assert.False(session.InMovementMode);
    }

    [Fact]
    public void OverlandCommandMenuIsMoveEncamp()
    {
        var session = Create(overland: true);

        Assert.Equal(
            MapMainMenuSession.OverlandMenuText,
            session.CurrentMenu.Text);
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
            new MapMainMenuResult(
                MapMainMenuCommand.OverlandStep,
                Ended: true,
                Choice: '\0'),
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
        Assert.Equal(MapMainMenuSession.ExitMenuText, session.CurrentMenu.Text);
    }

    [Fact]
    public void ExitReturnsToTheCommandMenuWithTheFirstOptionHighlighted()
    {
        var session = Create();
        session.HandleKey(MenuKey.Character('M'));
        // A later menu left the highlight past Exit's one option.
        highlight.Value = 4;

        // The one-option Exit menu brings horizontalChoice back to 1
        // (menucore.pas, lines 209-210); Enter answers 'E' (line 364).
        var result = session.HandleKey(MenuKey.Enter);

        Assert.Equal(MapMainMenuCommand.ExitMovement, result.Command);
        Assert.False(result.Ended);
        Assert.False(state.HandlesMovementInput);
        Assert.Equal(MapMainMenuSession.CommandMenuText, session.CurrentMenu.Text);
        Assert.Equal(0, session.CurrentMenu.Selection);
    }

    [Fact]
    public void ForwardStepEndsTheMenuAndKeepsExtendedMode()
    {
        var session = Create();
        session.HandleKey(MenuKey.Character('M'));

        var result = session.HandleKey(MenuKey.Up);

        Assert.Equal(
            new MapMainMenuResult(MapMainMenuCommand.MoveForward, true, '\0'),
            result);
        Assert.False(session.IsActive);
        session.Begin(overland: false);
        Assert.Equal(MapMainMenuSession.ExitMenuText, session.CurrentMenu.Text);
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
        Assert.Equal(MapMainMenuCommand.None, session.HandleKey(MenuKey.Escape).Command);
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

        Assert.Equal(MapMainMenuSession.CommandMenuText, session.CurrentMenu.Text);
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
        Assert.Equal(session.CurrentMenu.Options.ToList().FindIndex(o => o.Hotkey == key), highlight.Value);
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
            new MapMainMenuResult(MapMainMenuCommand.Encamp, true, 'E'),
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
            new MapMainMenuResult(MapMainMenuCommand.Look, true, 'L'),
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
    [InlineData(MenuScanCode.Home, MapMainMenuCharacterStep.Head)]
    [InlineData((byte)32, MapMainMenuCharacterStep.Head)]
    public void ExtendedKeysInTheCommandMenuSelectACharacter(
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

    [Fact]
    public void KeypadDigitsInTheCommandMenuSelectACharacter()
    {
        var session = Create();

        Assert.Equal(
            MapMainMenuCharacterStep.Previous,
            session.HandleKey(MenuKey.Character('8')).Character);
        Assert.Equal(
            MapMainMenuCharacterStep.Head,
            session.HandleKey(MenuKey.Character('5')).Character);
    }

    [Fact]
    public void OverlandEncampEndsTheMenu()
    {
        var session = Create(overland: true);
        highlight.Value = 1;

        var result = session.HandleKey(MenuKey.Character('E'));

        Assert.Equal(
            new MapMainMenuResult(MapMainMenuCommand.Encamp, true, 'E'),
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
                (char)scanCode,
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
            new MapMainMenuResult(MapMainMenuCommand.OverlandStep, true, ' '),
            result);
    }

    [Fact]
    public void OverlandExitReturnsToMoveEncamp()
    {
        var session = Create(overland: true);
        session.HandleKey(MenuKey.Character('M'));

        var result = session.HandleKey(MenuKey.Character('e'));

        Assert.Equal(MapMainMenuCommand.ExitMovement, result.Command);
        Assert.Equal(MapMainMenuSession.OverlandMenuText, session.CurrentMenu.Text);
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
