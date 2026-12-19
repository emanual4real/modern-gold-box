namespace ChampionsOfKrynn.Presentation.MainMenu;

/// <summary>
/// GDVars.horizontalChoice less one: the option the last bottom-row menu
/// left highlighted. Every MenuHorizontal call starts on it, and falls back
/// to the first option when it is past the menu's options
/// (menucore.pas, lines 209-210).
/// </summary>
public sealed class SharedHorizontalChoice
{
    public int Value { get; set; }

    /// <summary>
    /// The highlight a menu with <paramref name="optionCount"/> options
    /// starts on (menucore.pas, lines 209-210), stored back as the source
    /// does.
    /// </summary>
    public int ClampTo(int optionCount)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(optionCount);
        if ((uint)Value >= (uint)optionCount)
        {
            Value = 0;
        }
        return Value;
    }
}
