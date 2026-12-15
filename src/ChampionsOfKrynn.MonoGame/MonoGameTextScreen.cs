using ChampionsOfKrynn.Formats.Presentation;
using ModernGoldBox.Presentation;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace ChampionsOfKrynn.MonoGame;

public sealed class MonoGameTextScreen : ITextScreen
{
    public const int Width = 320;
    public const int Height = 200;
    public const int CharacterWidth = 8;
    public const int CharacterHeight = 8;

    private readonly List<Cell> cells = [];
    private Texture2D? pixel;
    private byte[]? gameFont;

    public bool UsesOriginalFont => gameFont is not null;

    public bool HighContrast { get; set; }

    public void Initialize(
        GraphicsDevice device,
        byte[]? originalFont = null)
    {
        pixel?.Dispose();
        pixel = new Texture2D(device, 1, 1);
        pixel.SetData([Color.White]);
        gameFont = originalFont?.ToArray();
    }

    public void Clear()
    {
        cells.Clear();
    }

    public void ClearArea(
        int left,
        int top,
        int width,
        int height)
    {
        cells.RemoveAll(cell =>
            cell.Column >= left &&
            cell.Column < left + width &&
            cell.Row >= top &&
            cell.Row < top + height);
    }

    public void Write(
        int column,
        int row,
        byte foreground,
        byte background,
        string text)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(column);
        ArgumentOutOfRangeException.ThrowIfNegative(row);
        ArgumentNullException.ThrowIfNull(text);
        ClearArea(column, row, text.Length, 1);
        cells.Add(new(
            column,
            row,
            foreground,
            background,
            text));
    }

    public void Draw(SpriteBatch spriteBatch)
    {
        if (pixel is null)
        {
            return;
        }

        foreach (var cell in cells)
        {
            DrawCell(spriteBatch, pixel, cell);
        }
    }

    /// <summary>
    /// Draws text immediately instead of storing it as a cell, so an overlay
    /// can draw over the screen without changing what the screen holds.
    /// </summary>
    public void DrawText(
        SpriteBatch spriteBatch,
        int column,
        int row,
        byte foreground,
        byte background,
        string text)
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        ArgumentNullException.ThrowIfNull(text);
        if (pixel is null)
        {
            return;
        }
        DrawCell(
            spriteBatch,
            pixel,
            new(column, row, foreground, background, text));
    }

    private void DrawCell(
        SpriteBatch spriteBatch,
        Texture2D pixel,
        Cell cell)
    {
        var (foregroundIndex, backgroundIndex) =
            ResolveColors(
                cell.Foreground,
                cell.Background);
        var foreground =
            EgaPalette.Color(foregroundIndex);
        var background =
            EgaPalette.Color(backgroundIndex);
        var x = cell.Column * CharacterWidth;
        var y = cell.Row * CharacterHeight;
        spriteBatch.Draw(
            pixel,
            new Rectangle(
                x,
                y,
                cell.Text.Length * CharacterWidth,
                CharacterHeight),
            background);
        if (gameFont is null)
        {
            DrawSyntheticText(
                spriteBatch,
                pixel,
                cell.Text,
                x,
                y,
                foreground);
        }
        else
        {
            DrawGameFontText(
                spriteBatch,
                pixel,
                gameFont,
                cell.Text,
                x,
                y,
                foreground);
        }
    }

    private (byte Foreground, byte Background) ResolveColors(
        byte foreground,
        byte background)
    {
        if (!HighContrast)
        {
            return (foreground, background);
        }
        return foreground == 0 && background != 0
            ? ((byte)0, (byte)15)
            : ((byte)15, (byte)0);
    }

    public void Dispose()
    {
        pixel?.Dispose();
        pixel = null;
        gameFont = null;
    }

    private static void DrawSyntheticText(
        SpriteBatch spriteBatch,
        Texture2D pixel,
        string text,
        int x,
        int y,
        Color color)
    {
        for (var index = 0; index < text.Length; index++)
        {
            var glyph = Glyph(text[index]);
            for (var row = 0; row < glyph.Length; row++)
            {
                for (var column = 0; column < 5; column++)
                {
                    if ((glyph[row] & 1 << 4 - column) == 0)
                    {
                        continue;
                    }
                    spriteBatch.Draw(
                        pixel,
                        new Rectangle(
                            x + index * CharacterWidth + column + 1,
                            y + row,
                            1,
                            1),
                        color);
                }
            }
        }
    }

    private static void DrawGameFontText(
        SpriteBatch spriteBatch,
        Texture2D pixel,
        byte[] font,
        string text,
        int x,
        int y,
        Color color)
    {
        for (var index = 0; index < text.Length; index++)
        {
            var glyph = GameFontCodec.Glyph(font, text[index]);
            for (var row = 0; row < CharacterHeight; row++)
            {
                for (var column = 0; column < CharacterWidth; column++)
                {
                    if (!GameFontCodec.IsPixelSet(
                            glyph,
                            row,
                            column))
                    {
                        continue;
                    }
                    spriteBatch.Draw(
                        pixel,
                        new Rectangle(
                            x + index * CharacterWidth + column,
                            y + row,
                            1,
                            1),
                        color);
                }
            }
        }
    }

    private static byte[] Glyph(char character) =>
        char.ToUpperInvariant(character) switch
        {
            'A' => [0b01110, 0b10001, 0b10001, 0b11111, 0b10001, 0b10001, 0b10001],
            'B' => [0b11110, 0b10001, 0b10001, 0b11110, 0b10001, 0b10001, 0b11110],
            'C' => [0b01111, 0b10000, 0b10000, 0b10000, 0b10000, 0b10000, 0b01111],
            'D' => [0b11110, 0b10001, 0b10001, 0b10001, 0b10001, 0b10001, 0b11110],
            'E' => [0b11111, 0b10000, 0b10000, 0b11110, 0b10000, 0b10000, 0b11111],
            'F' => [0b11111, 0b10000, 0b10000, 0b11110, 0b10000, 0b10000, 0b10000],
            'G' => [0b01111, 0b10000, 0b10000, 0b10111, 0b10001, 0b10001, 0b01111],
            'H' => [0b10001, 0b10001, 0b10001, 0b11111, 0b10001, 0b10001, 0b10001],
            'I' => [0b11111, 0b00100, 0b00100, 0b00100, 0b00100, 0b00100, 0b11111],
            'J' => [0b00111, 0b00010, 0b00010, 0b00010, 0b10010, 0b10010, 0b01100],
            'K' => [0b10001, 0b10010, 0b10100, 0b11000, 0b10100, 0b10010, 0b10001],
            'L' => [0b10000, 0b10000, 0b10000, 0b10000, 0b10000, 0b10000, 0b11111],
            'M' => [0b10001, 0b11011, 0b10101, 0b10101, 0b10001, 0b10001, 0b10001],
            'N' => [0b10001, 0b11001, 0b10101, 0b10011, 0b10001, 0b10001, 0b10001],
            'O' => [0b01110, 0b10001, 0b10001, 0b10001, 0b10001, 0b10001, 0b01110],
            'P' => [0b11110, 0b10001, 0b10001, 0b11110, 0b10000, 0b10000, 0b10000],
            'Q' => [0b01110, 0b10001, 0b10001, 0b10001, 0b10101, 0b10010, 0b01101],
            'R' => [0b11110, 0b10001, 0b10001, 0b11110, 0b10100, 0b10010, 0b10001],
            'S' => [0b01111, 0b10000, 0b10000, 0b01110, 0b00001, 0b00001, 0b11110],
            'T' => [0b11111, 0b00100, 0b00100, 0b00100, 0b00100, 0b00100, 0b00100],
            'U' => [0b10001, 0b10001, 0b10001, 0b10001, 0b10001, 0b10001, 0b01110],
            'V' => [0b10001, 0b10001, 0b10001, 0b10001, 0b10001, 0b01010, 0b00100],
            'W' => [0b10001, 0b10001, 0b10001, 0b10101, 0b10101, 0b11011, 0b10001],
            'X' => [0b10001, 0b10001, 0b01010, 0b00100, 0b01010, 0b10001, 0b10001],
            'Y' => [0b10001, 0b10001, 0b01010, 0b00100, 0b00100, 0b00100, 0b00100],
            'Z' => [0b11111, 0b00001, 0b00010, 0b00100, 0b01000, 0b10000, 0b11111],
            '0' => [0b01110, 0b10001, 0b10011, 0b10101, 0b11001, 0b10001, 0b01110],
            '1' => [0b00100, 0b01100, 0b00100, 0b00100, 0b00100, 0b00100, 0b01110],
            '2' => [0b01110, 0b10001, 0b00001, 0b00010, 0b00100, 0b01000, 0b11111],
            '3' => [0b11110, 0b00001, 0b00001, 0b01110, 0b00001, 0b00001, 0b11110],
            '4' => [0b00010, 0b00110, 0b01010, 0b10010, 0b11111, 0b00010, 0b00010],
            '5' => [0b11111, 0b10000, 0b10000, 0b11110, 0b00001, 0b00001, 0b11110],
            '6' => [0b01110, 0b10000, 0b10000, 0b11110, 0b10001, 0b10001, 0b01110],
            '7' => [0b11111, 0b00001, 0b00010, 0b00100, 0b01000, 0b01000, 0b01000],
            '8' => [0b01110, 0b10001, 0b10001, 0b01110, 0b10001, 0b10001, 0b01110],
            '9' => [0b01110, 0b10001, 0b10001, 0b01111, 0b00001, 0b00001, 0b01110],
            '-' => [0, 0, 0, 0b11111, 0, 0, 0],
            ':' => [0, 0b00100, 0, 0, 0, 0b00100, 0],
            '/' => [0b00001, 0b00010, 0b00010, 0b00100, 0b01000, 0b01000, 0b10000],
            '(' => [0b00010, 0b00100, 0b01000, 0b01000, 0b01000, 0b00100, 0b00010],
            ')' => [0b01000, 0b00100, 0b00010, 0b00010, 0b00010, 0b00100, 0b01000],
            '.' => [0, 0, 0, 0, 0, 0b00110, 0b00110],
            ' ' => [0, 0, 0, 0, 0, 0, 0],
            _ => [0b11111, 0b00001, 0b00010, 0b00100, 0b00000, 0b00100, 0b00100],
        };

    private sealed record Cell(
        int Column,
        int Row,
        byte Foreground,
        byte Background,
        string Text);
}
