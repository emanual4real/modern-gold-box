using ChampionsOfKrynn.Formats.Presentation;
using ChampionsOfKrynn.Presentation.Frames;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ChampionsOfKrynn.MonoGame;

public sealed class MonoGameFrameRenderer : IDisposable
{
    private const int BorderSymbolFrame = 20;
    private const int FrameCount =
        OriginalFrameLayout.WindowFrameTileCount;
    private readonly DaxPicture? symbols;
    private readonly PictureRasterService raster = new();
    private Texture2D? atlas;

    public MonoGameFrameRenderer(DaxPicture? symbols)
    {
        this.symbols = symbols;
    }

    public void DrawWindowFrame(
        SpriteBatch spriteBatch,
        MonoGameTextScreen screen,
        bool plainMiddle = true,
        int junction0 = 0,
        int junction1 = 0,
        int junction2 = 0)
    {
        if (!TryAtlas(spriteBatch, screen, out var border))
        {
            return;
        }

        for (var column = 0; column < 40; column++)
        {
            DrawTile(
                spriteBatch,
                border,
                column,
                0,
                OriginalFrameLayout.WindowTopTile(
                    column,
                    junction0,
                    junction1,
                    junction2));
            DrawTile(spriteBatch, border, column, 23, 0);
        }
        for (var row = 0; row < 24; row++)
        {
            var tile =
                OriginalFrameLayout.WindowSideTile(
                    row,
                    plainMiddle);
            DrawTile(spriteBatch, border, 0, row, tile);
            DrawTile(spriteBatch, border, 39, row, tile);
        }
    }

    public void DrawViewFrame(
            SpriteBatch spriteBatch,
            MonoGameTextScreen screen,
            int junction0 = 0,
            int junction1 = 0,
            int junction2 = 0)
        {
            DrawWindowFrame(
                spriteBatch,
                screen,
                plainMiddle: false,
                junction0: junction0,
                junction1: junction1,
                junction2: junction2);
            if (!TryAtlas(spriteBatch, screen, out var border))
            {
                return;
            }
            DrawRow(spriteBatch, border, 16, 0);
            for (var row = 0; row <= 16; row++)
            {
                DrawTile(
                    spriteBatch,
                    border,
                    16,
                    row,
                    OriginalFrameLayout.ViewDividerTile(row));
            }
            for (var column = 2; column <= 14; column++)
            {
                DrawTile(spriteBatch, border, column, 2, 0);
                DrawTile(spriteBatch, border, column, 14, 0);
            }
            for (var row = 2; row <= 14; row++)
            {
                DrawTile(
                    spriteBatch,
                    border,
                    2,
                    row,
                    OriginalFrameLayout.InsetLeftTile(row));
                DrawTile(
                    spriteBatch,
                    border,
                    14,
                    row,
                    OriginalFrameLayout.InsetRightTile(row));
            }
        }

        public void DrawRowDivider(
            SpriteBatch spriteBatch,
            MonoGameTextScreen screen,
            int junction0 = 0,
            int junction1 = 0,
            int junction2 = 0)
        {
            DrawWindowFrame(
                spriteBatch,
                screen,
                plainMiddle: false,
                junction0: junction0,
                junction1: junction1,
                junction2: junction2);
            if (TryAtlas(spriteBatch, screen, out var border))
            {
                DrawRow(spriteBatch, border, 16, 0);
            }
        }

        public void DrawMemorizeFrame(
            SpriteBatch spriteBatch,
            MonoGameTextScreen screen,
            int junction0 = 0,
            int junction1 = 0,
            int junction2 = 0)
        {
            ClearBox(screen, 1, 1, 38, 16);
            DrawWindowFrame(
                spriteBatch,
                screen,
                plainMiddle: false,
                junction0: junction0,
                junction1: junction1,
                junction2: junction2);
            if (TryAtlas(spriteBatch, screen, out var border))
            {
                DrawRow(spriteBatch, border, 16, 0);
            }
        }

        public void DrawCombatFrame(
            SpriteBatch spriteBatch,
            MonoGameTextScreen screen,
            int junction0 = 0,
            int junction1 = 0,
            int junction2 = 0)
        {
            ClearBox(screen, 0, 0, 39, 23);
            if (!TryAtlas(spriteBatch, screen, out var border))
            {
                return;
            }
            DrawTop(
                spriteBatch,
                border,
                junction0,
                junction1,
                junction2);
            for (var row = 0; row <= 22; row++)
            {
                var tile =
                    OriginalFrameLayout.CombatSideTile(row);
                DrawTile(spriteBatch, border, 0, row, tile);
                DrawTile(spriteBatch, border, 22, row, tile);
                DrawTile(spriteBatch, border, 39, row, tile);
            }
            DrawRow(spriteBatch, border, 22, 0);
        }

        public void DrawCharacterSheetFrame(
            SpriteBatch spriteBatch,
            MonoGameTextScreen screen,
            int junction0 = 0,
            int junction1 = 0,
            int junction2 = 0)
        {
            ClearBox(screen, 0, 0, 39, 23);
            if (!TryAtlas(spriteBatch, screen, out var border))
            {
                return;
            }
            foreach (var row in new[] { 0, 8, 16, 20, 23 })
            {
                for (var column = 0; column < 40; column++)
                {
                    DrawTile(
                        spriteBatch,
                        border,
                        column,
                        row,
                        row == 0
                            ? OriginalFrameLayout.WindowTopTile(
                                column,
                                junction0,
                                junction1,
                                junction2)
                            : 0);
                }
            }
            for (var row = 0; row <= 22; row++)
            {
                var tile =
                    OriginalFrameLayout.SheetSideTile(row);
                DrawTile(spriteBatch, border, 0, row, tile);
                DrawTile(spriteBatch, border, 39, row, tile);
            }
            for (var row = 9; row <= 19; row++)
            {
                DrawTile(
                    spriteBatch,
                    border,
                    19,
                    row,
                    OriginalFrameLayout.SheetDividerTile(row));
            }
        }

        public void DrawTitleInset(
            SpriteBatch spriteBatch,
            MonoGameTextScreen screen,
            int junction0 = 0,
            int junction1 = 0,
            int junction2 = 0)
        {
            DrawWindowFrame(
                spriteBatch,
                screen,
                junction0: junction0,
                junction1: junction1,
                junction2: junction2);
            if (!TryAtlas(spriteBatch, screen, out var border))
            {
                return;
            }
            DrawRow(spriteBatch, border, 2, 0);
            DrawTile(spriteBatch, border, 0, 3, 3);
            DrawTile(spriteBatch, border, 39, 3, 3);
        }

        public static void ClearBox(
            MonoGameTextScreen screen,
            int left,
            int top,
            int right,
            int bottom)
        {
            ArgumentNullException.ThrowIfNull(screen);
            if (right < left || bottom < top)
            {
                throw new ArgumentException(
                    "The clear rectangle is inverted.");
            }
            screen.ClearArea(
                left,
                top,
                right - left + 1,
                bottom - top + 1);
        }

    public void DrawCreditsFrame(
        SpriteBatch spriteBatch,
        MonoGameTextScreen screen)
    {
        if (!TryAtlas(spriteBatch, screen, out var border))
        {
            return;
        }

        for (var row = 0; row < 24; row++)
        {
            if (OriginalFrameLayout.IsCreditsRule(row))
            {
                for (var column = 0; column < 40; column++)
                {
                    DrawTile(
                        spriteBatch,
                        border,
                        column,
                        row,
                        0);
                }
                continue;
            }

            var tile =
                OriginalFrameLayout.CreditsSideTile(row);
            DrawTile(spriteBatch, border, 0, row, tile);
            DrawTile(spriteBatch, border, 39, row, tile);
        }
    }

    public void Dispose()
    {
        atlas?.Dispose();
        atlas = null;
    }

    private bool TryAtlas(
        SpriteBatch spriteBatch,
        MonoGameTextScreen screen,
        out Texture2D border)
    {
        if (symbols is null ||
            symbols.Frames.Count <
                BorderSymbolFrame + FrameCount)
        {
            DrawFallback(screen);
            border = null!;
            return false;
        }

        atlas ??= RenderAtlas(spriteBatch.GraphicsDevice);
        border = atlas;
        return true;
    }

    private Texture2D RenderAtlas(GraphicsDevice device)
    {
        var pixels =
            new Color[FrameCount * 8 * 8];
        for (var frame = 0; frame < FrameCount; frame++)
        {
            var source = raster.CreateMask(
                symbols!,
                BorderSymbolFrame + frame,
                13).Pixels;
            for (var y = 0; y < 8; y++)
            {
                for (var x = 0; x < 8; x++)
                {
                    var color = source[y * 8 + x];
                    pixels[
                        y * FrameCount * 8 +
                        frame * 8 +
                        x] = EgaPalette.Color(
                            color);
                }
            }
        }

        var result = new Texture2D(
            device,
            FrameCount * 8,
            8);
        result.SetData(pixels);
        return result;
    }

    private static void DrawTile(
        SpriteBatch spriteBatch,
        Texture2D atlas,
        int column,
        int row,
        int frame)
    {
        spriteBatch.Draw(
            atlas,
            new Rectangle(
                column * 8,
                row * 8,
                8,
                8),
            new Rectangle(frame * 8, 0, 8, 8),
            Color.White);
    }

    private static void DrawTop(
        SpriteBatch spriteBatch,
        Texture2D border,
        int junction0,
        int junction1,
        int junction2)
    {
        for (var column = 0; column < 40; column++)
        {
            DrawTile(
                spriteBatch,
                border,
                column,
                0,
                OriginalFrameLayout.WindowTopTile(
                    column,
                    junction0,
                    junction1,
                    junction2));
        }
    }

    private static void DrawRow(
        SpriteBatch spriteBatch,
        Texture2D border,
        int row,
        int tile)
    {
        for (var column = 0; column < 40; column++)
        {
            DrawTile(
                spriteBatch,
                border,
                column,
                row,
                tile);
        }
    }

    private static void DrawFallback(
        MonoGameTextScreen screen)
    {
        var horizontal =
            "+" + new string('-', 38) + "+";
        screen.Write(0, 0, 15, 0, horizontal);
        for (var row = 1; row < 24; row++)
        {
            screen.Write(0, row, 15, 0, "|");
            screen.Write(39, row, 15, 0, "|");
        }
        screen.Write(
            0,
            23,
            15,
            0,
            horizontal);
    }
}
