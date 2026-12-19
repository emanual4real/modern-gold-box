using ChampionsOfKrynn.Core.Exploration;
using ChampionsOfKrynn.Presentation.MainMenu;

namespace ChampionsOfKrynn.Presentation.Exploration;

/// <summary>
/// The player's command menu on the map, explore.pas:MapMainMenu
/// (lines 309-468): the 3D command menu, the 3D Exit (move) menu, the
/// overland Move Encamp menu and the overland Exit menu, each read by
/// menucore.pas:MenuHorizontal with reinterpret True.
/// </summary>
/// <remarks>
/// <para>
/// GDVars.extendedMode is the shared <see cref="ExplorationMenuState"/>
/// (Movement is 1), and GDVars.horizontalChoice the shared
/// <see cref="SharedHorizontalChoice"/>. Both outlive one menu call: after
/// a step the next call shows Exit again.
/// </para>
/// <para>
/// The session decides which menu is up, routes keys and keeps the mode
/// and highlight; the host performs each <see cref="MapMainMenuCommand"/>.
/// The host also owns line 324 (<c>zone1^.moveLocked := 0</c> on every
/// call, before <see cref="Begin"/>) and lines 464-467 (the bottomClear
/// ClearBox when the menu ends, ExplorationSession.EndMainMenu).
/// </para>
/// <para>
/// extendedMode resets: <see cref="ResetMovementMode"/> stands for
/// eclvm.pas:GameLoop, line 2101 and gameinit.pas, lines 202 and 308.
/// eclvm.pas:EclCombat (lines 916-917, 1006), EclWho (1637-1638, 1644)
/// and EclProgram (1800-1801, 1824) clear it and restore it afterwards,
/// and combatst.pas, line 867 clears it inside EclCombat's save and
/// restore, so none of them changes the mode the next menu sees. Inside
/// them the cleared mode only gates the mouse branches of MenuHorizontal
/// (menucore.pas, lines 284 and 316), which are not ported.
/// </para>
/// </remarks>
public sealed class MapMainMenuSession
{
    /// <summary>MenuHorizontal's query color (explore.pas, line 331).</summary>
    public const byte QueryColor = 13;

    /// <summary>The menu text color: LightGreen.</summary>
    public const byte MenuColor = 10;

    /// <summary>The hotkey and highlight color: White.</summary>
    public const byte HighlightColor = 15;

    public const string CommandMenuText =
        "Move Area Cast View Encamp Search Look";

    public const string OverlandMenuText = "Move Encamp";

    public const string ExitMenuText = "Exit";

    private readonly ExplorationMenuState state;
    private readonly SharedHorizontalChoice highlight;
    private readonly Func<bool> currentCharacterOkay;
    private readonly HorizontalMenuSession commandMenu =
        new(CommandMenuText);
    private readonly HorizontalMenuSession overlandMenu =
        new(OverlandMenuText);
    private readonly HorizontalMenuSession exitMenu =
        new(ExitMenuText);

    /// <param name="state">GDVars.extendedMode, shared with the movement service.</param>
    /// <param name="highlight">GDVars.horizontalChoice, shared with every bottom-row menu.</param>
    /// <param name="currentCharacterOkay">
    /// Whether <c>curChar^.status = OKAY</c> (explore.pas, line 346;
    /// ExplorationMenuPolicy.CanCast).
    /// </param>
    public MapMainMenuSession(
        ExplorationMenuState state,
        SharedHorizontalChoice highlight,
        Func<bool> currentCharacterOkay)
    {
        this.state = state ?? throw new ArgumentNullException(nameof(state));
        this.highlight = highlight ??
            throw new ArgumentNullException(nameof(highlight));
        this.currentCharacterOkay = currentCharacterOkay ??
            throw new ArgumentNullException(nameof(currentCharacterOkay));
    }

    /// <summary>True between <see cref="Begin"/> and a key that ends the menu.</summary>
    public bool IsActive { get; private set; }

    /// <summary>
    /// The overland variant (interfaceState OVERLAND) rather than the 3D
    /// one (VIEW_3D), as given to <see cref="Begin"/>.
    /// </summary>
    public bool IsOverland { get; private set; }

    /// <summary>GDVars.extendedMode: true while the Exit (move) menu is up.</summary>
    public bool InMovementMode => state.HandlesMovementInput;

    /// <summary>
    /// The menu MenuHorizontal shows now, with its highlight set from the
    /// shared choice, which falls back to the first option when it is past
    /// this menu's options (menucore.pas, lines 209-210).
    /// </summary>
    public HorizontalMenuSession CurrentMenu
    {
        get
        {
            var menu = InMovementMode
                ? exitMenu
                : IsOverland
                    ? overlandMenu
                    : commandMenu;
            menu.Select(highlight.ClampTo(menu.Options.Count));
            return menu;
        }
    }

    /// <summary>
    /// Starts one MapMainMenu call. <paramref name="overland"/> picks the
    /// overland branch (lines 420-461) over the 3D one (lines 326-418).
    /// <paramref name="wildernessOn"/> is zone0^.wildOn, which the
    /// overland branch needs (line 420).
    /// </summary>
    /// <returns>
    /// Null while the menu is up. In the overland interface with wildOn 0
    /// no menu is shown and MapMainMenu returns at once: the result is an
    /// ended <see cref="MapMainMenuCommand.OverlandStep"/> with no facing
    /// and choice NONE, so GameLoop runs vmRun, ResolveMovement (a step in
    /// the current facing unless moveLocked is 255) and searchLocation
    /// (eclvm.pas, lines 2124-2142).
    /// </returns>
    public MapMainMenuResult? Begin(bool overland, bool wildernessOn = true)
    {
        IsOverland = overland;
        if (overland &&
            !OverlandMenuPolicy.CanEnterMovementMenu(wildernessOn))
        {
            // SOURCE DEFECT: explore.pas, lines 312, 420 and 468: with
            // wildOn = 0 the overland branch is skipped and MapMainMenu
            // returns its local choice, which nothing assigned. C# needs a
            // defined value; the port returns NONE (#0), which is not 'E',
            // so GameLoop goes on to vmRun and the overland step. Garbage
            // equal to 'E' or 'e' would have entered camp instead. No
            // production script hands control back here: ECL1 #16 sets
            // wildOn to 1 at its initial entry and clears it only before
            // NEWECL (16 at $80BA, $814B, $8365, $87B0), and the scripts
            // that then run in the overland interface, the outposts ECL1
            // #17 and #18, leave only by NEWECL.
            IsActive = false;
            return new(
                MapMainMenuCommand.OverlandStep,
                Ended: true,
                Choice: '\0');
        }
        IsActive = true;
        return null;
    }

    /// <summary>
    /// eclvm.pas:GameLoop, line 2101 and gameinit.pas, lines 202 and 308:
    /// extendedMode := 0.
    /// </summary>
    public void ResetMovementMode()
    {
        state.ExitMovementMode();
    }

    /// <summary>Applies one key to the menu that is up.</summary>
    public MapMainMenuResult HandleKey(MenuKey key)
    {
        if (!IsActive)
        {
            throw new InvalidOperationException(
                "The map menu is not up; call Begin first.");
        }

        var menu = CurrentMenu;
        var answer = MenuHorizontalInput.Route(
            menu,
            key,
            reinterpret: true);
        highlight.Value = menu.Selection;
        if (answer is not { } chosen)
        {
            return new(MapMainMenuCommand.None);
        }

        var result = InMovementMode
            ? IsOverland
                ? OverlandExit(chosen)
                : Exit3D(chosen)
            : IsOverland
                ? OverlandCommands(chosen)
                : Commands3D(chosen);
        if (result.Ended)
        {
            IsActive = false;
        }
        return result;
    }

    // explore.pas, lines 330-374.
    private MapMainMenuResult Commands3D(MenuHorizontalAnswer answer)
    {
        if (answer.Extended)
        {
            // Lines 370-374: viewchar.pas:SelectPrevNextChar.
            var step = answer.Choice switch
            {
                (char)MenuScanCode.Up => MapMainMenuCharacterStep.Previous,
                (char)MenuScanCode.Down => MapMainMenuCharacterStep.Next,
                _ => MapMainMenuCharacterStep.Head,
            };
            return new(
                MapMainMenuCommand.SelectCharacter,
                Character: step);
        }

        switch (answer.Choice)
        {
            case 'M':
                state.EnterMovementMode();
                return new(MapMainMenuCommand.EnterMovement);
            case 'A':
                return new(MapMainMenuCommand.ToggleArea);
            case 'C':
                if (!currentCharacterOkay())
                {
                    return new(MapMainMenuCommand.None);
                }
                highlight.Value = 0;
                return new(MapMainMenuCommand.Cast);
            case 'V':
                highlight.Value = 0;
                return new(MapMainMenuCommand.View);
            case 'E':
                highlight.Value = 0;
                return new(MapMainMenuCommand.Encamp, true, 'E');
            case 'S':
                return new(MapMainMenuCommand.ToggleSearch);
            case 'L':
                return new(MapMainMenuCommand.Look, true, 'L');
            default:
                // Escape (#0) and Space: no case matches; the menu is
                // shown again.
                return new(MapMainMenuCommand.None);
        }
    }

    // explore.pas, lines 375-416.
    private MapMainMenuResult Exit3D(MenuHorizontalAnswer answer)
    {
        if (!answer.Extended)
        {
            if (answer.Choice != 'E')
            {
                return new(MapMainMenuCommand.None);
            }
            // Line 379.
            ExplorationInputPolicy.Resolve3D(state, ExplorationInput.Exit);
            return new(MapMainMenuCommand.ExitMovement);
        }

        if (ToInput(answer.Choice) is not { } input ||
            ExplorationInputPolicy.Resolve3D(state, input).Action
                is not { } action)
        {
            // Any other extended key: no case matches (lines 382-414).
            return new(MapMainMenuCommand.None);
        }

        return action switch
        {
            // Lines 383-388: the step ends the menu and returns NONE.
            Exploration3DInputAction.MoveForward =>
                new(MapMainMenuCommand.MoveForward, true, '\0'),
            Exploration3DInputAction.TurnAround =>
                new(MapMainMenuCommand.TurnAround),
            Exploration3DInputAction.TurnLeft =>
                new(MapMainMenuCommand.TurnLeft),
            Exploration3DInputAction.TurnRight =>
                new(MapMainMenuCommand.TurnRight),
            _ => throw new InvalidOperationException(
                "Unsupported 3D exploration input action."),
        };
    }

    // explore.pas, lines 423-436.
    private MapMainMenuResult OverlandCommands(MenuHorizontalAnswer answer)
    {
        if (answer.Extended)
        {
            // Lines 425-436 act only on ordinary keys.
            return new(MapMainMenuCommand.None);
        }
        switch (answer.Choice)
        {
            case 'M':
                state.EnterMovementMode();
                return new(MapMainMenuCommand.EnterMovement);
            case 'E':
                highlight.Value = 0;
                return new(MapMainMenuCommand.Encamp, true, 'E');
            default:
                return new(MapMainMenuCommand.None);
        }
    }

    // explore.pas, lines 437-460.
    private MapMainMenuResult OverlandExit(MenuHorizontalAnswer answer)
    {
        if (!answer.Extended)
        {
            if (answer.Choice != 'E')
            {
                return new(MapMainMenuCommand.None);
            }
            // Line 444.
            ExplorationInputPolicy.ResolveOverland(
                state,
                ExplorationInput.Exit);
            return new(MapMainMenuCommand.ExitMovement);
        }

        // Lines 446-458: every extended key ends the menu; only the eight
        // directions change the facing, so another key (the keypad 5,
        // reinterpreted as 32) steps in the old facing.
        // SOURCE DEFECT: explore.pas, line 468 returns the scan code, and
        // eclvm.pas:GameLoop, line 2107 tests UpCase(cmd) = 'E', so an
        // extended key whose scan code is 69 or 101 ('E', 'e'; Ctrl-F8 is
        // 101) here is taken for Encamp. Choice keeps the scan code so the
        // host can repeat that test.
        var facing = ToInput(answer.Choice) is { } input
            ? ExplorationInputPolicy.ResolveOverland(state, input).Facing
            : null;
        return new(
            MapMainMenuCommand.OverlandStep,
            true,
            answer.Choice,
            Facing: facing);
    }

    private static ExplorationInput? ToInput(char scanCode) =>
        (byte)scanCode switch
        {
            MenuScanCode.Up => ExplorationInput.Up,
            MenuScanCode.Down => ExplorationInput.Down,
            MenuScanCode.Left => ExplorationInput.Left,
            MenuScanCode.Right => ExplorationInput.Right,
            MenuScanCode.PageUp => ExplorationInput.PageUp,
            MenuScanCode.PageDown => ExplorationInput.PageDown,
            MenuScanCode.Home => ExplorationInput.Home,
            MenuScanCode.End => ExplorationInput.End,
            _ => null,
        };
}
