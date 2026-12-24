using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ModernGoldBox.Presentation;

namespace ModernGoldBox.MonoGame;

/// <summary>
/// An <see cref="IndexedCanvas"/> shown in the 320x200 frame. A game that still draws through <see cref="MonoGameTextScreen"/>
/// uses it for the screens that are shared code (the menus draw into a canvas): it draws the part of the canvas that screen
/// owns, opaque, over what the text grid holds.
/// </summary>
public sealed class CanvasLayer : IDisposable
{
    private readonly Color[] colors;
    private Texture2D? texture;

    public CanvasLayer(int width = MonoGameTextScreen.Width, int height = MonoGameTextScreen.Height)
    {
        Canvas = new IndexedCanvas(width, height);
        colors = new Color[width * height];
    }

    public IndexedCanvas Canvas { get; }

    /// <summary>
    /// Draws a pixel rectangle of the canvas at the same place in the frame. The rest of the canvas is not drawn, so it never covers the
    /// game's own screen. With <paramref name="transparent"/> the pixels of color 0 show what is under them (the frame of the screen).
    /// </summary>
    public void DrawRegion(GraphicsDevice device, SpriteBatch spriteBatch, int x, int y, int width, int height, bool transparent = false)
    {
        ArgumentNullException.ThrowIfNull(device);
        ArgumentNullException.ThrowIfNull(spriteBatch);
        x = Math.Max(0, x);
        y = Math.Max(0, y);
        width = Math.Min(width, Canvas.Width - x);
        height = Math.Min(height, Canvas.Height - y);
        if (width <= 0 || height <= 0)
        {
            return;
        }
        texture ??= new Texture2D(device, Canvas.Width, Canvas.Height);
        for (var row = y; row < y + height; row++)
        {
            for (var column = x; column < x + width; column++)
            {
                var index = row * Canvas.Width + column;
                colors[index] = transparent && Canvas.Pixels[index] == 0 ? Color.Transparent : EgaPalette.Color(Canvas.Pixels[index]);
            }
        }
        texture.SetData(colors);
        var region = new Rectangle(x, y, width, height);
        spriteBatch.Draw(texture, region, region, Color.White);
    }

    public void Dispose() => texture?.Dispose();
}
