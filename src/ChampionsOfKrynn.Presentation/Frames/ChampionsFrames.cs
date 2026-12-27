using ChampionsOfKrynn.Formats.Presentation;
using ModernGoldBox.Formats;
using ModernGoldBox.Presentation;

namespace ChampionsOfKrynn.Presentation.Frames;

/// <summary>border.pas's frames drawn into a canvas, from the border symbols (8x8 pictures 20 to 37).</summary>
public sealed class ChampionsFrames(DaxPicture? symbols)
{
    private const int FirstSymbol = 20;
    private const int Cell = 8;

    // The symbols' magenta is the key color, shown black (as MonoGameFrameRenderer draws the same frames).
    private const byte KeyColor = 13;

    private readonly PictureRasterService raster = new();

    /// <summary>The moons' places on the top edge.</summary>
    public (int First, int Second, int Third) Junctions { get; set; }

    /// <summary>The frame round the arena and the side panel (charhlp.pas:DisplayCombatInterface).</summary>
    public void DrawCombatFrame(IndexedCanvas canvas)
    {
        CanvasText.ClearRect(canvas, 0, 0, 39, 23);
        DrawTop(canvas);
        for (var row = 0; row <= 22; row++)
        {
            var tile = OriginalFrameLayout.CombatSideTile(row);
            Put(canvas, 0, row, tile);
            Put(canvas, 22, row, tile);
            Put(canvas, 39, row, tile);
        }

        DrawRow(canvas, 22);
    }

    /// <summary>The outer frame with plain sides and a clear inside (border.pas:DrawWindowFrame(True)).</summary>
    public void DrawWindowFrame(IndexedCanvas canvas)
    {
        CanvasText.ClearRect(canvas, 0, 0, 39, 23);
        DrawTop(canvas);
        DrawRow(canvas, 23);
        for (var row = 0; row < 24; row++)
        {
            var tile = OriginalFrameLayout.WindowSideTile(row);
            Put(canvas, 0, row, tile);
            Put(canvas, 39, row, tile);
        }
    }

    /// <summary>The outer frame with a rule across row 2, for the full-screen spell lists (border.pas:DrawTitleInset).</summary>
    public void DrawTitleInset(IndexedCanvas canvas)
    {
        CanvasText.ClearRect(canvas, 0, 0, 39, 23);
        DrawTop(canvas);
        DrawRow(canvas, 23);
        for (var row = 0; row < 24; row++)
        {
            var tile = OriginalFrameLayout.WindowSideTile(row);
            Put(canvas, 0, row, tile);
            Put(canvas, 39, row, tile);
        }

        DrawRow(canvas, 2);
        Put(canvas, 0, 3, 3);
        Put(canvas, 39, 3, 3);
    }

    /// <summary>The frame of the character sheet (border.pas:DrawCharacterSheetFrame).</summary>
    public void DrawCharacterSheetFrame(IndexedCanvas canvas)
    {
        CanvasText.ClearRect(canvas, 0, 0, 39, 23);
        DrawTop(canvas);
        foreach (var row in new[] { 8, 16, 20, 23 })
        {
            DrawRow(canvas, row);
        }

        for (var row = 0; row <= 22; row++)
        {
            var tile = OriginalFrameLayout.SheetSideTile(row);
            Put(canvas, 0, row, tile);
            Put(canvas, 39, row, tile);
        }

        for (var row = 9; row <= 19; row++)
        {
            Put(canvas, 19, row, OriginalFrameLayout.SheetDividerTile(row));
        }
    }

    /// <summary>The banded frame of the credits screen (border.pas:DrawCreditsFrame, 97-122).</summary>
    public void DrawCreditsFrame(IndexedCanvas canvas)
    {
        CanvasText.ClearRect(canvas, 1, 1, 38, 22);
        for (var row = 0; row < 24; row++)
        {
            if (OriginalFrameLayout.IsCreditsRule(row))
            {
                DrawRow(canvas, row);
                continue;
            }

            var tile = OriginalFrameLayout.CreditsSideTile(row);
            Put(canvas, 0, row, tile);
            Put(canvas, 39, row, tile);
        }
    }

    private void DrawTop(IndexedCanvas canvas)
    {
        for (var column = 0; column < 40; column++)
        {
            Put(canvas, column, 0, OriginalFrameLayout.WindowTopTile(column, Junctions.First, Junctions.Second, Junctions.Third));
        }
    }

    private void DrawRow(IndexedCanvas canvas, int row)
    {
        for (var column = 0; column < 40; column++)
        {
            Put(canvas, column, row, 0);
        }
    }

    private void Put(IndexedCanvas canvas, int column, int row, int tile)
    {
        if (symbols is not null && FirstSymbol + tile < symbols.Frames.Count)
        {
            var pixels = raster.CreateMask(symbols, FirstSymbol + tile, KeyColor).Pixels;
            canvas.Draw(pixels, Cell, Cell, column * Cell, row * Cell);
        }
    }
}
