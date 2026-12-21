namespace ModernGoldBox.Presentation;

/// <summary>
/// A frame of palette indexes, one byte a pixel: what the games' blitters draw
/// into before the host turns it into colors.
/// </summary>
public sealed class IndexedCanvas
{
    public IndexedCanvas(int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(width, 0);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(height, 0);
        Width = width;
        Height = height;
        Pixels = new byte[checked(width * height)];
    }

    public int Width { get; }
    public int Height { get; }
    public byte[] Pixels { get; }

    public byte this[int x, int y] => Pixels[y * Width + x];

    public void Clear(byte color = 0) => Array.Fill(Pixels, color);

    /// <summary>Fills a rectangle, clipped to the canvas.</summary>
    public void Fill(int x, int y, int width, int height, byte color)
    {
        for (var row = Math.Max(0, y); row < Math.Min(Height, y + height); row++)
        {
            for (var column = Math.Max(0, x); column < Math.Min(Width, x + width); column++)
            {
                Pixels[row * Width + column] = color;
            }
        }
    }

    /// <summary>
    /// Copies a picture in, clipped to the canvas. Pixels of the transparent
    /// color leave what is there.
    /// </summary>
    public void Draw(
        ReadOnlySpan<byte> pixels,
        int width,
        int height,
        int x,
        int y,
        byte? transparent = null)
    {
        if (pixels.Length != checked(width * height))
        {
            throw new ArgumentException("The pixels do not fit the size given.", nameof(pixels));
        }
        for (var row = 0; row < height; row++)
        {
            var targetRow = y + row;
            if ((uint)targetRow >= (uint)Height)
            {
                continue;
            }
            for (var column = 0; column < width; column++)
            {
                var targetColumn = x + column;
                var color = pixels[row * width + column];
                if ((uint)targetColumn < (uint)Width && color != transparent)
                {
                    Pixels[targetRow * Width + targetColumn] = color;
                }
            }
        }
    }
}
