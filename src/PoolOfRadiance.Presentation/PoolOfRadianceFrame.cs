using ModernGoldBox.Presentation;

namespace PoolOfRadiance.Presentation;

/// <summary>The window frame, drawn from the frame symbols.</summary>
public static class PoolOfRadianceFrame
{
    private const int Corner = 276, Vertical = 277, Horizontal = 278;

    /// <summary>Clears the cells inside and frames them.</summary>
    public static void Window(
        IndexedCanvas canvas, PoolOfRadianceGraphics graphics, int left, int top, int right, int bottom)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(graphics);
        CanvasText.ClearRect(canvas, left, top, right, bottom);
        for (var column = left; column <= right; column++)
        {
            Put(canvas, graphics, column, top - 1, Horizontal);
            Put(canvas, graphics, column, bottom + 1, Horizontal);
        }
        for (var row = top; row <= bottom; row++)
        {
            Put(canvas, graphics, left - 1, row, Vertical);
            Put(canvas, graphics, right + 1, row, Vertical);
        }
        foreach (var column in new[] { left - 1, right + 1 })
        {
            Put(canvas, graphics, column, top - 1, Corner);
            Put(canvas, graphics, column, bottom + 1, Corner);
        }
    }

    private static void Put(IndexedCanvas canvas, PoolOfRadianceGraphics graphics, int column, int row, int symbol)
    {
        if (graphics.Symbol(symbol) is { } pixels)
        {
            canvas.Draw(pixels, 8, 8, column * 8, row * 8);
        }
    }
}
