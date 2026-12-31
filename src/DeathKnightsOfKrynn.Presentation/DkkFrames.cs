using ModernGoldBox.Presentation;

namespace DeathKnightsOfKrynn.Presentation;

/// <summary>
/// The screen frames (border.pas, DKK): the window, the exploration view, the row divider, the memorize screen, the combat
/// screen, the character sheet and the title inset, drawn in the 8x8 symbols of set 4 (symbols 256 and up), with the three
/// moons' phases in the top row at columns 8, 19 and 30.
/// </summary>
// PORT DEFECT: the source hides and shows the mouse cursor around every routine; the port draws the cursor apart from the
// frame, so there is nothing to hide (border.pas:49-80 and following).
public sealed class DkkFrames(DkkGraphics graphics)
{
    /// <summary>The layouts of <see cref="DrawWindowFrame"/>.</summary>
    public enum WindowLayout
    {
        /// <summary>Clears rows 1..22 inside the frame; the bottom row is row 23.</summary>
        Full = 0,

        /// <summary>Clears the whole screen; the bottom row is row 22.</summary>
        WholeScreen = 1,

        /// <summary>Clears rows 1..16 inside the frame, leaving the rows below; the bottom row is row 23.</summary>
        Upper = 2,
    }

    private const int SetBase = DkkGraphics.BorderSetFirst;
    private const int PlainColumn = 263;
    private const int PlainRow = 260;

    // gdconsts.pas:borderTopRow, borderBottomRow, dividerRow, insetColumn, dualPaneColumn, combatLeftColumn, combatRightColumn
    // and combatMidColumn (307-340).
    private static readonly byte[] TopRow =
    [
        0, 4, 4, 4, 4, 4, 4, 5, 4, 6, 4, 4, 4, 4, 4, 4, 4, 4, 5, 4, 6, 4, 4, 4,
        4, 4, 4, 4, 4, 5, 4, 6, 4, 4, 4, 4, 4, 4, 4, 1,
    ];

    private static readonly byte[] BottomRow =
    [
        2, 4, 4, 4, 4, 4, 4, 4, 4, 4, 4, 4, 4, 4, 4, 4, 4, 4, 4, 4, 4, 4, 4, 4,
        4, 4, 4, 4, 4, 4, 4, 4, 4, 4, 4, 4, 4, 4, 4, 3,
    ];

    private static readonly byte[] DividerRow =
    [
        10, 4, 4, 4, 4, 4, 4, 4, 4, 4, 4, 4, 4, 4, 4, 4, 4, 4, 4, 4, 4, 4, 4, 4,
        4, 4, 4, 4, 4, 4, 4, 4, 4, 4, 4, 4, 4, 4, 4, 11,
    ];

    private static readonly byte[] InsetColumn =
    [
        8, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 9, 0, 7, 7, 7, 7, 7, 7,
        7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 2,
    ];

    private static readonly byte[] DualPaneColumn =
        [8, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 7, 9];

    private static readonly byte[] CombatLeftColumn =
        [3, 7, 7, 7, 7, 7, 7, 7, 10, 7, 7, 7, 7, 7, 7, 7, 10, 7, 7, 7, 10, 7];

    private static readonly byte[] CombatRightColumn =
        [7, 7, 7, 7, 7, 7, 7, 7, 11, 7, 7, 7, 7, 7, 7, 7, 11, 7, 7, 7, 11, 7, 7];

    private static readonly byte[] CombatMidColumn = [8, 7, 7, 7, 7, 7, 7, 7, 12, 7, 7, 7, 9, 0];

    /// <summary>border.pas:ClearBox (186-211): blackens the cells from the upper left to the lower right, corners included.</summary>
    public static void ClearBox(IndexedCanvas canvas, int x1, int y1, int x2, int y2) =>
        CanvasText.ClearRect(canvas, x1, y1, x2, y2);

    /// <summary>border.pas:DrawWindowFrame (41-61): the outer frame and its moon phase junctions.</summary>
    public void DrawWindowFrame(IndexedCanvas canvas, WindowLayout layout, IReadOnlyList<int> moonPhases)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(moonPhases);
        int bottomRow;
        switch (layout)
        {
            case WindowLayout.Full:
                bottomRow = 23;
                ClearBox(canvas, 1, 1, 38, 22);
                break;
            case WindowLayout.WholeScreen:
                bottomRow = 22;
                ClearBox(canvas, 0, 0, 39, 23);
                break;
            case WindowLayout.Upper:
                bottomRow = 23;
                ClearBox(canvas, 1, 1, 38, 16);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(layout));
        }
        for (var column = 0; column < 40; column++)
        {
            Put(canvas, column, 0, SetBase + TopTile(column, moonPhases));
            Put(canvas, column, bottomRow, SetBase + BottomRow[column]);
        }
        for (var row = 1; row < bottomRow; row++)
        {
            Put(canvas, 0, row, PlainColumn);
            Put(canvas, 39, row, PlainColumn);
        }
    }

    /// <summary>gametime.pas:ClockDisplay (43-48): the three moons' symbols alone, over the top border.</summary>
    public void DrawMoons(IndexedCanvas canvas, IReadOnlyList<int> moonPhases)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(moonPhases);
        foreach (var column in (int[])[8, 19, 30])
        {
            Put(canvas, column, 0, SetBase + TopTile(column, moonPhases));
        }
    }

    /// <summary>border.pas:DrawViewFrame (63-80): the exploration layout.</summary>
    public void DrawViewFrame(IndexedCanvas canvas, IReadOnlyList<int> moonPhases)
    {
        DrawWindowFrame(canvas, WindowLayout.Full, moonPhases);
        for (var column = 0; column < 40; column++)
        {
            Put(canvas, column, 16, SetBase + DividerRow[column]);
        }
        for (var row = 0; row <= 16; row++)
        {
            Put(canvas, 16, row, SetBase + InsetColumn[row]);
        }
        Put(canvas, 2, 2, 256);
        Put(canvas, 14, 2, 257);
        Put(canvas, 2, 14, 258);
        Put(canvas, 14, 14, 259);
        for (var column = 3; column <= 13; column++)
        {
            Put(canvas, column, 2, PlainRow);
            Put(canvas, column, 14, PlainRow);
        }
        for (var row = 3; row <= 13; row++)
        {
            Put(canvas, 2, row, PlainColumn);
            Put(canvas, 14, row, PlainColumn);
        }
    }

    /// <summary>border.pas:DrawRowDivider (82-88): the outer frame and a rule across row 16.</summary>
    public void DrawRowDivider(IndexedCanvas canvas, IReadOnlyList<int> moonPhases)
    {
        DrawWindowFrame(canvas, WindowLayout.Full, moonPhases);
        DrawRule(canvas, 16);
    }

    /// <summary>border.pas:DrawMemorizeFrame (90-100): like the row divider, but only rows 1..16 are cleared.</summary>
    public void DrawMemorizeFrame(IndexedCanvas canvas, IReadOnlyList<int> moonPhases)
    {
        DrawWindowFrame(canvas, WindowLayout.Upper, moonPhases);
        DrawRule(canvas, 16);
    }

    /// <summary>border.pas:DrawCombatFrame (102-113): the whole screen cleared, a pane column at 22 and no row 23.</summary>
    public void DrawCombatFrame(IndexedCanvas canvas, IReadOnlyList<int> moonPhases)
    {
        DrawWindowFrame(canvas, WindowLayout.WholeScreen, moonPhases);
        for (var row = 0; row <= 22; row++)
        {
            Put(canvas, 22, row, SetBase + DualPaneColumn[row]);
        }
    }

    /// <summary>border.pas:DrawCharSheetFrame (115-165): the character sheet's frame and its three rules.</summary>
    // SOURCE DEFECT: border.pas:158 reads gdconsts.pas:combatLeftColumn[22] for the left side of row 22, but the table has 22 entries
    // (0..21). The value read is whatever follows the table in memory; the port uses 7, the plain column symbol of every other
    // row, which C# requires since it cannot read past the end of the array.
    public void DrawCharSheetFrame(IndexedCanvas canvas, IReadOnlyList<int> moonPhases)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(moonPhases);
        ClearBox(canvas, 0, 0, 39, 23);
        for (var column = 0; column < 40; column++)
        {
            Put(canvas, column, 0, SetBase + TopTile(column, moonPhases));
            Put(canvas, column, 23, SetBase + BottomRow[column]);
            if (column is not 0 and not 39)
            {
                Put(canvas, column, 8, PlainRow);
                Put(canvas, column, 16, PlainRow);
                Put(canvas, column, 20, PlainRow);
            }
        }
        for (var row = 1; row <= 22; row++)
        {
            Put(canvas, 0, row, SetBase + (row < CombatLeftColumn.Length ? CombatLeftColumn[row] : (byte)7));
            Put(canvas, 39, row, SetBase + CombatRightColumn[row]);
        }
        for (var row = 8; row <= 20; row++)
        {
            Put(canvas, 19, row, SetBase + CombatMidColumn[row - 8]);
        }
    }

    /// <summary>border.pas:DrawTitleInset (167-173): the outer frame and a rule across row 2.</summary>
    public void DrawTitleInset(IndexedCanvas canvas, IReadOnlyList<int> moonPhases)
    {
        DrawWindowFrame(canvas, WindowLayout.Full, moonPhases);
        DrawRule(canvas, 2);
    }

    private void DrawRule(IndexedCanvas canvas, int row)
    {
        for (var column = 0; column < 40; column++)
        {
            Put(canvas, column, row, SetBase + DividerRow[column]);
        }
    }

    // The moon junctions: the first moon's phase + 21 at column 8, the second's + 13 at 19, the third's + 17 at 30.
    private static int TopTile(int column, IReadOnlyList<int> moonPhases) =>
        column switch
        {
            8 => moonPhases[0] + 21,
            19 => moonPhases[1] + 13,
            30 => moonPhases[2] + 17,
            _ => TopRow[column],
        };

    /// <summary>sym8x8.pas:Put8x8Sym with combat False: the symbol is copied opaque; symbol 0 and a missing set draw nothing.</summary>
    public void Put(IndexedCanvas canvas, int column, int row, int symbol)
    {
        if (graphics.Symbol(symbol) is { } pixels)
        {
            canvas.Draw(
                pixels,
                DkkGraphics.SymbolSize,
                DkkGraphics.SymbolSize,
                column * DkkGraphics.SymbolSize,
                row * DkkGraphics.SymbolSize);
        }
    }
}
