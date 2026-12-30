namespace ChampionsOfKrynn.Presentation.Camp;

public enum CampScreenMode
{
    /// <summary>The shared camp screens (<see cref="ModernGoldBox.Presentation.CampScreens"/>) are up.</summary>
    Menus,
    View,
    Icon,

    /// <summary>The shared Cast screen is up for the map's Cast or an item's spell.</summary>
    Cast,
    CopyProtection,

    /// <summary>A save slot was picked: the notice, the write and any message; the quit question follows.</summary>
    Saving,
}
