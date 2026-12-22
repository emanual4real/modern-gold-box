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
}

/// <summary>
/// The exploration screen's menu in the 3D view (explore.pas:MapMainMenu, VIEW_3D branch, 99-147, DKK): the words "Move Area Cast View
/// Encamp Search Look"; Move switches to the arrow-key mode, whose menu is "Exit", where the arrows walk and turn and Escape (or Exit)
/// goes back.
/// </summary>
// Unimplemented: the other six words of the menu (explore.pas:108-129: Area, Cast, View, Encamp, Search, Look), the party selection
// by an extended key (explore.pas:130-134), and the overland (OVERLAND) branch (explore.pas:149-185); they wait for the automap, camp, character
// and party screens.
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

    private bool extendedMode;
    private int savedChoice = 1;

    /// <summary>True while the menu of arrow keys ("Exit") is up (GDVars.extendedMode).</summary>
    public bool ExtendedMode => extendedMode;

    /// <summary>Draws the menu that fits the mode, as the top of MapMainMenu's loop does (101-105, 140-143).</summary>
    public void Open(IndexedCanvas canvas)
    {
        if (!extendedMode)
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
            if (!extendedKey && answer == 0)
            {
                // #0: Move. ClearBottomLine (menucore.pas:654-657), then the arrow keys' menu.
                text.PrintSpaces(canvas, 0, 24, 0, 40);
                extendedMode = true;
            }
        }
        else if (!extendedKey)
        {
            if (answer == 0)
            {
                extendedMode = false;
            }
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
