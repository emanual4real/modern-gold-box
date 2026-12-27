namespace ChampionsOfKrynn.Presentation.MainMenu;

/// <summary>
/// GDVars.horizontalChoice less one: the option the last bottom-row menu
/// left highlighted. Every MenuHorizontal call starts on it, and falls back
/// to the first option when it is past the menu's options
/// (menucore.pas, lines 209-210); each menu applies that when it opens.
/// </summary>
public sealed class SharedHorizontalChoice
{
    public int Value { get; set; }
}
