using ChampionsOfKrynn.Formats.Presentation;
using ChampionsOfKrynn.Presentation.Frames;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ChampionsOfKrynn.MonoGame;

public sealed class MonoGameFrameRenderer : IDisposable
{
    private const int BorderSymbolFrame = 20;
    private const int FrameCount = 15;
    private readonly DaxPicture? symbols;
    private Texture2D? atlas;

    public MonoGameFrameRenderer(DaxPicture? symbols)
    {
        this.symbols = symbols;
    }

    public void DrawWindowFrame(
        SpriteBatch spriteBatch,
        MonoGameTextScreen screen)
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
                OriginalFrameLayout.WindowTopTile(column));
            DrawTile(spriteBatch, border, column, 23, 0);
        }
        for (var row = 0; row < 24; row++)
        {
            var tile =
                OriginalFrameLayout.WindowSideTile(row);
            DrawTile(spriteBatch, border, 0, row, tile);
            DrawTile(spriteBatch, border, 39, row, tile);
        }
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
            var source = symbols!.Frames[
                BorderSymbolFrame + frame];
            for (var y = 0; y < 8; y++)
            {
                for (var x = 0; x < 8; x++)
                {
                    var color = source[y * 8 + x];
                    pixels[
                        y * FrameCount * 8 +
                        frame * 8 +
                        x] = EgaPalette.Color(
                            color == 13
                                ? (byte)0
                                : color);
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
