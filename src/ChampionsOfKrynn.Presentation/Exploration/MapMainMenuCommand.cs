namespace ChampionsOfKrynn.Presentation.Exploration;

/// <summary>
/// What the host must do for one key of explore.pas:MapMainMenu
/// (lines 309-468). The session has already updated the menu mode and the
/// shared highlight; the host performs the game-side effect.
/// </summary>
public enum MapMainMenuCommand
{
    /// <summary>The key moved the highlight or did nothing (Escape, Space, unknown keys).</summary>
    None,

    /// <summary>Move: ClearBottomLine (BottomLine.Clear); the Exit menu follows (lines 335-338, 428-431).</summary>
    EnterMovement,

    /// <summary>Exit: back to the command menu (lines 379, 444).</summary>
    ExitMovement,

    /// <summary>Area: toggle the automap unless areaLock forbids it (lines 339-345).</summary>
    ToggleArea,

    /// <summary>
    /// Cast: Camp.NoncombatCastMenu (lines 346-349). Only returned when the
    /// current character is OKAY.
    /// </summary>
    Cast,

    /// <summary>View: ViewChar.ViewCharMenu (lines 350-353).</summary>
    View,

    /// <summary>Encamp: ends the menu (lines 354-357, 432-435).</summary>
    Encamp,

    /// <summary>Search: searchFlags xor 1, PrintPositionAndTime (lines 358-361).</summary>
    ToggleSearch,

    /// <summary>
    /// Look: searchFlags or 2, PrintPositionAndTime, AdvanceTime(1, 2),
    /// eclIp := searchLocation; ends the menu (lines 362-368).
    /// </summary>
    Look,

    /// <summary>
    /// An extended key in the 3D command menu: SelectPrevNextChar,
    /// DisplayParty, PrintPositionAndTime (lines 370-374).
    /// </summary>
    SelectCharacter,

    /// <summary>Up in the 3D Exit menu: MoveForward; ends the menu (lines 383-388).</summary>
    MoveForward,

    /// <summary>Down in the 3D Exit menu: facing + 4, no sound (lines 389-396).</summary>
    TurnAround,

    /// <summary>Left in the 3D Exit menu: facing + 6, step sound (lines 397-405).</summary>
    TurnLeft,

    /// <summary>Right in the 3D Exit menu: facing + 2, step sound (lines 406-414).</summary>
    TurnRight,

    /// <summary>
    /// Any extended key in the overland Exit menu: set the facing when the
    /// key is one of the eight directions, PrintPositionAndTime; ends the
    /// menu (lines 446-459).
    /// </summary>
    OverlandStep,
}
