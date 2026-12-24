using ModernGoldBox.Presentation.Menus;
using DeathKnightsOfKrynn.Core.Input;
using ModernGoldBox.Presentation;

namespace DeathKnightsOfKrynn.Presentation;

/// <summary>What the party is told to do by the exploration menu.</summary>
public enum ExplorationCommand
{
    MoveForward,
    TurnAround,
    TurnLeft,
    TurnRight,

    /// <summary>The Search word: searching on or off (explore.pas:119-122).</summary>
    ToggleSearch,

    /// <summary>The Look word: a turn of time and the after-move script once (explore.pas:123-128, eclvm.pas:1821-1830).</summary>
    Look,

    /// <summary>The Area word (explore.pas:108-113): the automap on or off, or "not here" when the area locks it.</summary>
    Area,

    /// <summary>The Cast word (explore.pas:114): the current member's spells, when the member is Okay.</summary>
    Cast,

    /// <summary>The View word (explore.pas:115): the current member's character sheet.</summary>
    View,

    /// <summary>An up or down arrow in the main menu (explore.pas:130-134): another member becomes current; <see cref="ExplorationMenus.MemberKey"/> says which.</summary>
    SelectMember,

    /// <summary>The Encamp word (explore.pas:118, eclvm.pas:1822-1823).</summary>
    Encamp,

    /// <summary>
    /// An overland arrow key (explore.pas:166-189): the facing is <see cref="ExplorationMenus.OverlandDirection"/>, and the party steps.
    /// </summary>
    StepOverland,
}

/// <summary>
/// The exploration screen's menu in the 3D view (explore.pas:MapMainMenu, VIEW_3D branch, 99-147, DKK): the words "Move Area Cast View
/// Encamp Search Look"; Move switches to the arrow-key mode, whose menu is "Exit", where the arrows walk and turn and Escape (or Exit)
/// goes back.
/// </summary>
// Area is built (the host toggles the automap). Cast and View are built (the host opens the spell menu and the character sheet).
// Area (explore.pas:108-113) is the host's: the automap, with "not here" when the area locks it.
public sealed class ExplorationMenus(HorizontalMenuView view)
{
    /// <summary>gdconsts.pas:dungeonMenu (1237) and exitMenu (1239).</summary>
    public const string DungeonMenu = "Move Area Cast View Encamp Search Look";

    public const string ExitMenu = "Exit";

    // gdconsts.pas / c_keys.pas: the extended key codes after a #0 prefix.
    private const char Up = (char)72;
    private const char Left = (char)75;
    private const char Right = (char)77;
    private const char Down = (char)80;

    /// <summary>The extended key (72 up, 80 down) of the last <see cref="ExplorationCommand.SelectMember"/>.</summary>
    public byte MemberKey { get; private set; }

    private bool extendedMode;
    private int savedChoice = 1;

    /// <summary>GDVars.interfaceState = OVERLAND with the wilderness on: the menu offers Move and Encamp only, and the arrows set the facing.</summary>
    public bool Overland { get; set; }

    /// <summary>The facing (0..7) that the last overland arrow key chose.</summary>
    public int OverlandDirection { get; private set; }

    /// <summary>True while the menu of arrow keys ("Exit") is up (GDVars.extendedMode).</summary>
    public bool ExtendedMode => extendedMode;

    /// <summary>Draws the menu that fits the mode, as the top of MapMainMenu's loop does (101-105, 140-143).</summary>
    public void Open(IndexedCanvas canvas)
    {
        if (!extendedMode && Overland)
        {
            // explore.pas:152-158: only Move (0) and Encamp (4) are offered.
            Array.Fill(view.Menu.Ordinals, (byte)255);
            byte count = 0;
            view.Menu.AppendChoice(0, ref count);
            view.Menu.AppendChoice(4, ref count);
            view.Menu.SelectedChoice = savedChoice;
            view.Open(canvas, "", DungeonMenu, allowExitKeys: true);
        }
        else if (!extendedMode)
        {
            view.Menu.EnableChoices(6);
            view.Menu.SelectedChoice = savedChoice;
            view.Open(canvas, "", DungeonMenu, allowExitKeys: true);
        }
        else
        {
            Array.Fill(view.Menu.Ordinals, (byte)255);
            view.Menu.EnableChoices(0);
            view.Open(canvas, "", ExitMenu, allowExitKeys: true);
        }
    }

    /// <summary>The click rules' view of the exploration screen: the 3D view with no party panel yet.</summary>
    public MenuClickContext Click { get; } = new() { Interface = InterfaceState.View3D };


    /// <summary>One key. Returns the command when the arrow keys of the move mode ask for one; the menu is open again afterwards.</summary>
    public ExplorationCommand? PressKey(IndexedCanvas canvas, char key, bool extended, CanvasText text)
    {
        var answer = view.PressKey(canvas, key, extended);
        return answer is null ? null : Handle(canvas, answer.Value, view.Menu.ExtendedKey, text);
    }

    /// <summary>
    /// A click on a character cell (menucore.pas:571-621). On the 3D view's cells while the arrow keys' menu is up it is the arrow of
    /// that cell; on the menu's row it picks the word; elsewhere with several words it is Escape.
    /// </summary>
    public ExplorationCommand? PressClick(IndexedCanvas canvas, int column, int row, CanvasText text)
    {
        Click.ExtendedMode = extendedMode;
        Click.Interface = Overland ? InterfaceState.Overland : InterfaceState.View3D;
        Click.WildernessOn = Overland;
        return view.PressClick(canvas, column, row, Click) is { } answer
            ? Handle(canvas, answer.Value, answer.Extended, text)
            : null;
    }

    private ExplorationCommand? Handle(IndexedCanvas canvas, byte answer, bool extendedKey, CanvasText text)
    {
        ExplorationCommand? command = null;
        var menu = view.Menu;
        if (!extendedMode)
        {
            savedChoice = menu.SelectedChoice;
            if (extendedKey)
            {
                // explore.pas:130-134: an extended key in the main menu goes to SelectAdjacentCharacter (Up and Down only; others change nothing there).
                if (!Overland && answer is 72 or 80)
                {
                    MemberKey = answer;
                    command = ExplorationCommand.SelectMember;
                }
            }
            else
            {
                switch (answer)
                {
                    case 0:
                        // #0: Move. ClearBottomLine (menucore.pas:654-657), then the arrow keys' menu.
                        text.PrintSpaces(canvas, 0, 24, 0, 40);
                        extendedMode = true;
                        break;
                    case 1 when !Overland:
                        command = ExplorationCommand.Area;
                        break;
                    case 2 when !Overland:
                        command = ExplorationCommand.Cast;
                        break;
                    case 3 when !Overland:
                        command = ExplorationCommand.View;
                        break;
                    case 4:
                        command = ExplorationCommand.Encamp;
                        break;
                    case 5 when !Overland:
                        command = ExplorationCommand.ToggleSearch;
                        break;
                    case 6 when !Overland:
                        command = ExplorationCommand.Look;
                        break;
                }
            }
        }
        else if (!extendedKey)
        {
            if (answer == 0)
            {
                extendedMode = false;
            }
        }
        else if (Overland)
        {
            // explore.pas:167-189: every extended answer ends the menu; the arrows, Page and Home and End keys set the facing, and
            // Escape leaves the arrow menu.
            // SOURCE DEFECT: explore.pas:173-183 sets done before the case, so Escape (and any other extended key) also ends the
            // menu and the party steps in its old facing; kept.
            var direction = answer switch
            {
                72 => 0,
                73 => 1,
                77 => 2,
                81 => 3,
                80 => 4,
                79 => 5,
                75 => 6,
                71 => 7,
                _ => -1,
            };
            if (direction >= 0)
            {
                OverlandDirection = direction;
            }
            if (answer == 27)
            {
                extendedMode = false;
            }
            command = ExplorationCommand.StepOverland;
        }
        else
        {
            switch ((char)answer)
            {
                case Up:
                    command = ExplorationCommand.MoveForward;
                    break;
                case Down:
                    command = ExplorationCommand.TurnAround;
                    break;
                case Left:
                    command = ExplorationCommand.TurnLeft;
                    break;
                case Right:
                    command = ExplorationCommand.TurnRight;
                    break;
                case (char)27:
                    extendedMode = false;
                    break;
            }
        }
        Open(canvas);
        return command;
    }
}
