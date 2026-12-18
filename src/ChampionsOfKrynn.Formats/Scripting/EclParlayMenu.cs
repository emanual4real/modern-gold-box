namespace ChampionsOfKrynn.Formats.Scripting;

/// <summary>
/// The rules of the ECL PARLAY command (eclvm.pas:EclParlay, lines
/// 1419-1440): a horizontal menu of five attitudes whose answer picks
/// which of the command's first five values is stored at the address in
/// its sixth argument.
/// </summary>
public static class EclParlayMenu
{
    /// <summary>The number of attitudes, and of values (vals, line 1424).</summary>
    public const int AttitudeCount = 5;

    /// <summary>
    /// The query MenuHorizontal prints before the menu: the Char ' '
    /// (line 1429), so the menu starts one column in.
    /// </summary>
    public const string Query = " ";

    /// <summary>
    /// The menu's words (line 1432, '~HAUGHTY ~SLY ~NICE ~MEEK ~ABUSIVE'),
    /// as HORIZONTAL MENU strings: EclHMenu would build the same '~' menu
    /// from them. The answer is the attitude's place in this list.
    /// </summary>
    public static IReadOnlyList<string> Attitudes { get; } =
        ["HAUGHTY", "SLY", "NICE", "MEEK", "ABUSIVE"];

    /// <summary>
    /// The word PARLAY writes for an answer: vals[sel] (line 1436), where
    /// vals is an array of Byte filled from GetEclVar's words (line 1431),
    /// so only the value's low byte is kept ({$R-} truncation).
    /// </summary>
    /// <param name="values">The command's first five resolved arguments.</param>
    /// <param name="selection">The menu's answer, 0 to 4.</param>
    public static ushort Value(IReadOnlyList<ushort> values, int selection)
    {
        ArgumentNullException.ThrowIfNull(values);
        if (values.Count != AttitudeCount)
        {
            throw new ArgumentException(
                "PARLAY has five attitude values.",
                nameof(values));
        }
        // MenuHorizontalCharacterSelect returns 255 only for a key that is
        // not a hotkey of the menu (eclmenu.pas, lines 959-965), and
        // MenuHorizontal returns only keys on the menu (menucore.pas, lines
        // 397-409). PARLAY's five hotkeys are distinct and Enter alone is
        // refused (enterOk False, line 1433), so sel is always 0-4 and
        // vals[sel] stays in range. A different answer is a caller error.
        ArgumentOutOfRangeException.ThrowIfNegative(selection);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(
            selection,
            AttitudeCount);
        return unchecked((byte)values[selection]);
    }
}
