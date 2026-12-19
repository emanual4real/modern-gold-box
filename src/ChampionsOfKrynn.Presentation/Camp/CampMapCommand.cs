namespace ChampionsOfKrynn.Presentation.Camp;

/// <summary>
/// A map menu command (explore.pas:MapMainMenu) that runs one of camp's
/// screens over the map without entering camp.
/// </summary>
public enum CampMapCommand
{
    /// <summary>'C', lines 346-349: Camp.NoncombatCastMenu.</summary>
    Cast,

    /// <summary>'V', lines 350-353: ViewChar.ViewCharMenu.</summary>
    View,
}
