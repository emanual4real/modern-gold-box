namespace ChampionsOfKrynn.Formats.Presentation;

public sealed class MapCursorOverlay
{
    public const int TileSize = 24;
    public const int PixelCount = TileSize * TileSize;

    private readonly byte[] cursor;
    private byte[]? background;

    public MapCursorOverlay(
        ReadOnlyMemory<byte> cursor)
    {
        if (cursor.Length != PixelCount)
        {
            throw new ArgumentException(
                "The map cursor must be exactly 24 by 24 pixels.",
                nameof(cursor));
        }
        this.cursor = cursor.ToArray();
    }

    public bool Visible => background is not null;

    public int X { get; private set; }

    public int Y { get; private set; }

    public byte[] Draw(
        int x,
        int y,
        ReadOnlyMemory<byte> source)
    {
        if (source.Length != PixelCount)
        {
            throw new ArgumentException(
                "The cursor background must be exactly 24 by 24 pixels.",
                nameof(source));
        }
        background = source.ToArray();
        X = x;
        Y = y;
        var composite = source.ToArray();
        for (var index = 0;
             index < PixelCount;
             index++)
        {
            if (cursor[index] != 0)
            {
                composite[index] = cursor[index];
            }
        }
        return composite;
    }

    public byte[] Restore()
    {
        if (background is not { } saved)
        {
            throw new InvalidOperationException(
                "The map cursor has no saved background.");
        }
        var result = saved.ToArray();
        background = null;
        return result;
    }
}
