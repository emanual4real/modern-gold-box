using ModernGoldBox.Formats;
using ModernGoldBox.Presentation;

namespace DeathKnightsOfKrynn.Presentation;

/// <summary>
/// Draws the exploration screen: the view frame (border.pas:DrawViewFrame,
/// lines 63-80) and the 3D view (view3d.pas:Display3DMapView and DrawBackdrop).
/// </summary>
public sealed class DkkViewRenderer
{
    public const int ScreenWidth = 320;
    public const int ScreenHeight = 200;

    // The view is composed at cell (2,2) and flushed one cell right and down
    // (blit.pas:FlushView, lines 756-835): the 88x88 view starts at cell 3,3.
    private const int ViewCell = 3;
    private const int ViewCells = 11;
    private const byte LightMagenta = 13;
    private const byte DarkGray = 8;

    // gdconsts.pas:skyColors, line 277.
    private static readonly byte[] SkyColors = [0, 15, 4, 11, 13, 2, 9, 14];

    // gdconsts.pas:sliceSymbolStart, sliceColumns and sliceRows.
    private static readonly int[] SliceSymbolStart = [0, 2, 6, 10, 22, 38, 54, 110, 132, 154];
    private static readonly int[] SliceColumns = [1, 1, 1, 3, 2, 2, 7, 2, 2, 1];
    private static readonly int[] SliceRows = [2, 4, 4, 4, 8, 8, 8, 11, 11, 2];

    // gdconsts.pas:borderTopRow, borderBottomRow, dividerRow, insetColumn, lines 307-326.
    private static readonly byte[] BorderTopRow =
    [
        0, 4, 4, 4, 4, 4, 4, 5, 4, 6, 4, 4, 4, 4, 4, 4, 4, 4, 5, 4, 6, 4, 4, 4,
        4, 4, 4, 4, 4, 5, 4, 6, 4, 4, 4, 4, 4, 4, 4, 1,
    ];

    private static readonly byte[] BorderBottomRow =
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

    private readonly ExplorationViewportBuilder viewports = new();

    public void Draw(IndexedCanvas canvas, DkkGraphics graphics, DkkViewScene scene)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(graphics);
        ArgumentNullException.ThrowIfNull(scene);
        DrawViewFrame(canvas, graphics, scene.MoonPhases);
        DrawView(canvas, graphics, scene);
    }

    /// <summary>border.pas:DrawViewFrame and DrawWindowFrame(0), lines 41-80.</summary>
    public static void DrawViewFrame(
        IndexedCanvas canvas,
        DkkGraphics graphics,
        IReadOnlyList<int> moonPhases)
    {
        // ClearBox(1, 1, 38, 22), line 49.
        canvas.Fill(8, 8, 38 * 8, 22 * 8, 0);
        const int bottomRow = 23;
        for (var column = 0; column < 40; column++)
        {
            var top = column switch
            {
                8 => moonPhases[0] + 21,
                19 => moonPhases[1] + 13,
                30 => moonPhases[2] + 17,
                _ => BorderTopRow[column],
            };
            PutSymbol(canvas, graphics, column, 0, DkkGraphics.BorderSetFirst + top);
            PutSymbol(canvas, graphics, column, bottomRow, DkkGraphics.BorderSetFirst + BorderBottomRow[column]);
        }
        for (var row = 1; row < bottomRow; row++)
        {
            PutSymbol(canvas, graphics, 0, row, 263);
            PutSymbol(canvas, graphics, 39, row, 263);
        }
        for (var column = 0; column < 40; column++)
        {
            PutSymbol(canvas, graphics, column, 16, DkkGraphics.BorderSetFirst + DividerRow[column]);
        }
        for (var row = 0; row <= 16; row++)
        {
            PutSymbol(canvas, graphics, 16, row, DkkGraphics.BorderSetFirst + InsetColumn[row]);
        }
        PutSymbol(canvas, graphics, 2, 2, 256);
        PutSymbol(canvas, graphics, 14, 2, 257);
        PutSymbol(canvas, graphics, 2, 14, 258);
        PutSymbol(canvas, graphics, 14, 14, 259);
        for (var column = 3; column <= 13; column++)
        {
            PutSymbol(canvas, graphics, column, 2, 260);
            PutSymbol(canvas, graphics, column, 14, 260);
        }
        for (var row = 3; row <= 13; row++)
        {
            PutSymbol(canvas, graphics, 2, row, 263);
            PutSymbol(canvas, graphics, 14, row, 263);
        }
    }

    /// <summary>view3d.pas:Display3DMapView, lines 275-494, with DrawBackdrop.</summary>
    private void DrawView(IndexedCanvas canvas, DkkGraphics graphics, DkkViewScene scene)
    {
        DrawBackdrop(canvas, graphics, scene);
        // view3d.pas:GetWallType, lines 209-218: no walls off the map in
        // scripts 0 and 80.
        var view = viewports.Build(
            scene.X,
            scene.Y,
            scene.Facing,
            (x, y, side) => scene.Map.WallType(x, y, side),
            scene.ScriptId is 0 or 80);
        foreach (var slice in view.Slices)
        {
            DrawWallSlice(canvas, graphics, slice);
        }
    }

    /// <summary>view3d.pas:DrawBackdrop, lines 120-145.</summary>
    private static void DrawBackdrop(IndexedCanvas canvas, DkkGraphics graphics, DkkViewScene scene)
    {
        var x = ViewCell * DkkGraphics.SymbolSize;
        var y = ViewCell * DkkGraphics.SymbolSize;
        // mapview.pas:DisplayMapView, lines 61-65 and 74.
        var sky = SkyColors[(scene.Event > 0x7F ? scene.SkyA : scene.SkyB) & 7];
        canvas.Fill(x, y, DkkGraphics.PictureSize, 44, sky);
        // paletteFloor is never set outside CGA, so it stays 0.
        canvas.Fill(x, y + 44, DkkGraphics.PictureSize, 2, 0);
        canvas.Fill(x, y + 46, DkkGraphics.PictureSize, 42, DarkGray);
        // Both pictures are loaded without a mask (gameinit.pas:228-229,
        // view3d.pas:441, gdconsts.pas:pictureMode), so they draw opaque.
        if ((scene.Event & 0x80) != 0)
        {
            DrawPicture(canvas, graphics.Backdrop, x, y);
        }
        else
        {
            DrawPicture(canvas, graphics.SkyGround, x, y);
            if (graphics.SkyGround is not null && scene.Hour >= 14)
            {
                DrawPicture(canvas, graphics.EveningSky, x, y);
            }
        }
    }

    private static void DrawPicture(IndexedCanvas canvas, DaxPicture? picture, int x, int y)
    {
        if (picture is not null)
        {
            canvas.Draw(picture.Frames[0], picture.PixelWidth, picture.Height, x, y);
        }
    }

    /// <summary>view3d.pas:DrawWallSlice, lines 154-173.</summary>
    private static void DrawWallSlice(
        IndexedCanvas canvas,
        DkkGraphics graphics,
        ExplorationWallSlice slice)
    {
        var symbolIndex = SliceSymbolStart[slice.Form];
        for (var cellY = slice.Row; cellY < SliceRows[slice.Form] + slice.Row; cellY++)
        {
            for (var cellX = slice.Column; cellX < SliceColumns[slice.Form] + slice.Column; cellX++)
            {
                if (cellY is >= 0 and <= ViewCells - 1 && cellX is >= 0 and <= ViewCells - 1)
                {
                    var symbol = graphics.WallSymbol(slice.WallType, symbolIndex);
                    if (symbol > 0 && graphics.Symbol(symbol) is { } pixels)
                    {
                        canvas.Draw(
                            pixels,
                            DkkGraphics.SymbolSize,
                            DkkGraphics.SymbolSize,
                            (cellX + ViewCell) * DkkGraphics.SymbolSize,
                            (cellY + ViewCell) * DkkGraphics.SymbolSize,
                            LightMagenta);
                    }
                }
                symbolIndex++;
            }
        }
    }

    /// <summary>sym8x8.pas:Put8x8Sym with combat False: the symbol is copied opaque.</summary>
    private static void PutSymbol(IndexedCanvas canvas, DkkGraphics graphics, int column, int row, int symbol)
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
