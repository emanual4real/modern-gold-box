using ModernGoldBox.Presentation;

namespace ChampionsOfKrynn.Presentation.MainMenu;

/// <summary>
/// The bottom text row, C_Screen.PROMPT_ROW (includes/c_screen.pas, line 8),
/// where the horizontal menus, prompts and bottom-line messages appear.
/// </summary>
public static class BottomLine
{
    /// <summary>C_Screen.PROMPT_ROW.</summary>
    public const int Row = 24;

    /// <summary>The row's width in text cells.</summary>
    public const int Width = 40;

    /// <summary>Black, the colour ClearBottomLine paints with.</summary>
    public const byte Black = 0;

    /// <summary>
    /// menucore.pas:ClearBottomLine (lines 437-440):
    /// <c>TextRend.printSpaces(0, PROMPT_ROW, Black, 40)</c>, forty spaces
    /// in black on black from column 0 (textrend.pas:PrintSpaces, lines
    /// 306-313, which paints fore- and background in the one colour).
    /// </summary>
    public static void Clear(ITextScreen screen)
    {
        ArgumentNullException.ThrowIfNull(screen);
        screen.Write(0, Row, Black, Black, new string(' ', Width));
    }
}
