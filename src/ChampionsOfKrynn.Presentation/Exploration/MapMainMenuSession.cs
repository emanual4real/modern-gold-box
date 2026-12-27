using ChampionsOfKrynn.Core.Exploration;
using ChampionsOfKrynn.Presentation.MainMenu;
using Krynn.Presentation;
using ModernGoldBox.Presentation;
using ModernGoldBox.Presentation.Menus;

namespace ChampionsOfKrynn.Presentation.Exploration;

/// <summary>
/// The player's command menu on the map, explore.pas:MapMainMenu (lines 309-468): the shared <see cref="ExplorationMenus"/> between
/// CoK's session and its host.
/// </summary>
/// <remarks>
/// <para>
/// GDVars.extendedMode is the shared <see cref="ExplorationMenuState"/> (Movement is 1), which the movement service reads. The map menu
/// keeps its own highlight, and leaves it in <see cref="SharedHorizontalChoice"/> for CoK's other bottom-row menus.
/// </para>
/// <para>
/// The host performs each <see cref="MapMainMenuCommand"/>. It also owns line 324 (<c>zone1^.moveLocked := 0</c> on every call, before
/// <see cref="Begin"/>) and lines 464-467 (the bottomClear ClearBox when the menu ends, ExplorationSession.EndMainMenu).
/// </para>
/// <para>
/// extendedMode resets: <see cref="ResetMovementMode"/> stands for eclvm.pas:GameLoop, line 2101 and gameinit.pas, lines 202 and 308.
/// </para>
/// </remarks>
public sealed class MapMainMenuSession
{
    /// <summary>MenuHorizontal's query color (explore.pas, line 331).</summary>
    public const byte QueryColor = 13;

    private readonly ExplorationMenuState state;
    private readonly SharedHorizontalChoice highlight;
    private readonly Func<bool> currentCharacterOkay;

    // The menu model draws as it goes; the host draws it where the player sees it (Draw), so this copy needs no font.
    private readonly IndexedCanvas scratch = new(320, 200);
    private readonly CanvasText blank = new(new byte[CanvasText.GlyphCount * CanvasText.CellSize]);
    private readonly ExplorationMenus menus;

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
        menus = new(new HorizontalMenuView(blank, new HorizontalMenu()));
    }

    /// <summary>True between <see cref="Begin"/> and an answer that ends the menu.</summary>
    public bool IsActive { get; private set; }

    /// <summary>
    /// The overland variant (interfaceState OVERLAND) rather than the 3D
    /// one (VIEW_3D), as given to <see cref="Begin"/>.
    /// </summary>
    public bool IsOverland { get; private set; }

    /// <summary>GDVars.extendedMode: true while the Exit (move) menu is up.</summary>
    public bool InMovementMode => state.HandlesMovementInput;

    /// <summary>The words shown.</summary>
    public string MenuText
    {
        get
        {
            Open();
            return menus.Menu.WorkMenu;
        }
    }

    /// <summary>The highlighted word, from 0.</summary>
    public int Selection
    {
        get
        {
            Open();
            return menus.Menu.SelectedChoice - 1;
        }
    }

    /// <summary>zone0^.wildX and wildY, for a click on the overland map.</summary>
    public (int X, int Y) WildCell
    {
        set => menus.WildCell = value;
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
    /// ended <see cref="MapMainMenuCommand.OverlandStep"/> with no facing,
    /// so GameLoop runs vmRun, ResolveMovement (a step in the current facing
    /// unless moveLocked is 255) and searchLocation (eclvm.pas, lines
    /// 2124-2142).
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
            return new(MapMainMenuCommand.OverlandStep, Ended: true);
        }
        IsActive = true;
        Open();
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

    /// <summary>Draws the menu's row on a canvas the host shows.</summary>
    public void Draw(IndexedCanvas canvas, CanvasText text)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(text);
        Open();
        new HorizontalMenuView(text, menus.Menu).Open(
            canvas,
            string.Empty,
            menus.ExtendedMode ? ExplorationMenus.ExitMenu : ExplorationMenus.DungeonMenu,
            allowExitKeys: true);
    }

    /// <summary>Applies one key to the menu that is up.</summary>
    public MapMainMenuResult HandleKey(MenuKey key)
    {
        Require();
        Open();
        menus.OverlandDirection = -1;
        return Result(menus.PressKey(scratch, key.Value, key.Extended, blank));
    }

    /// <summary>A click on a character cell of the screen (menucore.pas, lines 571-621).</summary>
    public MapMainMenuResult HandleClick(int column, int row)
    {
        Require();
        Open();
        menus.OverlandDirection = -1;
        return Result(menus.PressClick(scratch, column, row, blank));
    }

    private void Require()
    {
        if (!IsActive)
        {
            throw new InvalidOperationException(
                "The map menu is not up; call Begin first.");
        }
    }

    // The mode and interface may have changed since the menu was last drawn.
    private void Open()
    {
        if (!state.HandlesMovementInput)
        {
            menus.ResetMode();
        }
        menus.Overland = IsOverland;
        menus.Open(scratch);
    }

    private MapMainMenuResult Result(ExplorationCommand? command)
    {
        var wasMoving = state.HandlesMovementInput;
        if (menus.ExtendedMode)
        {
            state.EnterMovementMode();
        }
        else
        {
            state.ExitMovementMode();
        }
        highlight.Value = menus.Menu.SelectedChoice - 1;
        // SOURCE DEFECT: explore.pas, line 468 returns an extended key's scan code, and eclvm.pas:GameLoop, line 2107 tests
        // UpCase(cmd) = 'E', so a key with scan code 69 or 101 (Ctrl-F8) pressed overland is taken for Encamp. The port's keys never
        // send either code.
        var result = command switch
        {
            null when menus.ExtendedMode != wasMoving => new(
                menus.ExtendedMode ? MapMainMenuCommand.EnterMovement : MapMainMenuCommand.ExitMovement),
            null => new(MapMainMenuCommand.None),
            ExplorationCommand.Area => new(MapMainMenuCommand.ToggleArea),
            ExplorationCommand.ToggleSearch => new(MapMainMenuCommand.ToggleSearch),
            ExplorationCommand.Cast when !currentCharacterOkay() => new(MapMainMenuCommand.None),
            ExplorationCommand.Cast => new(MapMainMenuCommand.Cast),
            ExplorationCommand.View => new(MapMainMenuCommand.View),
            ExplorationCommand.Encamp => new(MapMainMenuCommand.Encamp, Ended: true),
            ExplorationCommand.Look => new(MapMainMenuCommand.Look, Ended: true),
            ExplorationCommand.SelectMember => new(
                MapMainMenuCommand.SelectCharacter,
                Character: menus.MemberKey == MenuScanCode.Up
                    ? MapMainMenuCharacterStep.Previous
                    : MapMainMenuCharacterStep.Next),
            ExplorationCommand.MoveForward => new(MapMainMenuCommand.MoveForward, Ended: true),
            ExplorationCommand.TurnAround => new(MapMainMenuCommand.TurnAround),
            ExplorationCommand.TurnLeft => new(MapMainMenuCommand.TurnLeft),
            ExplorationCommand.TurnRight => new(MapMainMenuCommand.TurnRight),
            ExplorationCommand.StepOverland => new MapMainMenuResult(
                MapMainMenuCommand.OverlandStep,
                Ended: true,
                // The shared menu's direction is 0..7 from north, clockwise, as OverlandFacing is.
                Facing: menus.OverlandDirection < 0 ? null : (OverlandFacing)menus.OverlandDirection),
            _ => throw new InvalidOperationException($"Unsupported map menu command {command}."),
        };
        // What the source leaves in horizontalChoice for the next bottom-row menu (explore.pas, lines 347, 351 and 357).
        if (result.Command is MapMainMenuCommand.Cast or MapMainMenuCommand.View or MapMainMenuCommand.Encamp)
        {
            highlight.Value = 0;
        }
        if (result.Ended)
        {
            IsActive = false;
        }
        return result;
    }
}
