namespace ModernGoldBox.Presentation;

/// <summary>
/// The 8x8 text of the Gold Box games drawn into an <see cref="IndexedCanvas"/>: one glyph a character cell,
/// 40 columns by 25 rows, a foreground and a background color a cell. This is textrend.pas's RenderChar,
/// PrintSpaces, DisplayString, ClearRect and RightAlignString (DKK) for the EGA adapter; the other adapters'
/// drawing is a host concern, so a canvas is always EGA-style indexed color.
/// </summary>
public sealed class CanvasText
{
    public const int Columns = 40;
    public const int Rows = 25;
    public const int CellSize = 8;
    public const int GlyphCount = 177;

    private readonly byte[] font;

    /// <param name="font">The glyph table: <see cref="GlyphCount"/> glyphs of eight rows, the left pixel in bit 7.</param>
    public CanvasText(byte[] font)
    {
        ArgumentNullException.ThrowIfNull(font);
        if (font.Length != GlyphCount * CellSize)
        {
            throw new ArgumentException($"A font must hold {GlyphCount} glyphs of {CellSize} bytes.", nameof(font));
        }
        this.font = font;
    }

    /// <summary>
    /// textrend.pas:RenderChar (235-283): <paramref name="count"/> copies of a glyph from a cell rightwards. A character is
    /// shown in upper case and its code modulo 64 picks the glyph (the font holds no lower case); a glyph index is used as is.
    /// </summary>
    public void RenderChar(IndexedCanvas canvas, int column, int row, byte foreground, byte background, int count, int character, bool isAscii)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        if (column > Columns - 1 || row > Rows - 1)
        {
            return;
        }
        var glyph = isAscii ? char.ToUpperInvariant((char)(character & 0xFF)) % 64 : character;
        if (glyph >= GlyphCount)
        {
            // SOURCE DEFECT (C# requirement): textrend.pas:253-254 reads gameFont^[charIdx] for any byte, past the 177 glyphs the file
            // holds; the port draws a blank cell instead of whatever memory follows.
            glyph = -1;
        }
        for (var copy = 0; copy < count; copy++)
        {
            DrawCell(canvas, column + copy, row, foreground, background, glyph);
        }
    }

    private void DrawCell(IndexedCanvas canvas, int column, int row, byte foreground, byte background, int glyph)
    {
        for (var line = 0; line < CellSize; line++)
        {
            var bits = glyph < 0 ? 0 : font[glyph * CellSize + line];
            for (var pixel = 0; pixel < CellSize; pixel++)
            {
                var x = column * CellSize + pixel;
                var y = row * CellSize + line;
                if ((uint)x < (uint)canvas.Width && (uint)y < (uint)canvas.Height)
                {
                    canvas.Pixels[y * canvas.Width + x] = (bits & 0x80 >> pixel) != 0 ? foreground : background;
                }
            }
        }
    }

    /// <summary>textrend.pas:PrintSpaces (285-291): blank cells in one color.</summary>
    public void PrintSpaces(IndexedCanvas canvas, int column, int row, byte color, int count)
    {
        if (column is < 0 or > Columns - 1 || row is < 0 or > Rows - 1)
        {
            return;
        }
        RenderChar(canvas, column, row, color, color, count, ' ', true);
    }

    /// <summary>textrend.pas:DisplayString (293-306): a string from a cell rightwards.</summary>
    public void DisplayString(IndexedCanvas canvas, int column, int row, byte foreground, byte background, string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (column > Columns - 1 || row > Columns - 1)
        {
            return;
        }
        foreach (var character in text)
        {
            RenderChar(canvas, column, row, foreground, background, 1, character, true);
            column++;
        }
    }

    /// <summary>textrend.pas:ClearRect (493-530): blackens the cells from the upper left to the lower right, corners included.</summary>
    public static void ClearRect(IndexedCanvas canvas, int upperLeftColumn, int upperLeftRow, int lowerRightColumn, int lowerRightRow)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        canvas.Fill(
            upperLeftColumn * CellSize,
            upperLeftRow * CellSize,
            (lowerRightColumn - upperLeftColumn + 1) * CellSize,
            (lowerRightRow - upperLeftRow + 1) * CellSize,
            0);
    }

    /// <summary>textrend.pas:RightAlignString (532-536): spaces in front until the string is <paramref name="width"/> long.</summary>
    public static string RightAlign(string text, int width)
    {
        ArgumentNullException.ThrowIfNull(text);
        return text.PadLeft(width);
    }
}
