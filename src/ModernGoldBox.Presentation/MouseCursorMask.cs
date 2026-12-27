namespace ModernGoldBox.Presentation;

/// <summary>
/// A graphics mouse cursor as the DOS mouse driver keeps it (INT 33h function 9): 16 rows of a screen (AND) mask and 16 rows of a cursor
/// (XOR) mask, one bit a pixel with the leftmost pixel in bit 15, and a hot spot. Each pixel under the cursor becomes
/// (pixel AND screen) XOR cursor, with a set bit standing for every bit of the colour index: AND 1 and XOR 0 leaves the screen,
/// AND 0 and XOR 0 is colour 0, AND 0 and XOR 1 is the brightest colour, and AND 1 and XOR 1 inverts the pixel.
/// </summary>
public sealed class MouseCursorMask
{
    public const int Size = 16;

    private readonly ushort[] screen;
    private readonly ushort[] cursor;

    private MouseCursorMask(ushort[] screen, ushort[] cursor, int hotX, int hotY)
    {
        this.screen = screen;
        this.cursor = cursor;
        HotX = hotX;
        HotY = hotY;
    }

    public int HotX { get; }

    public int HotY { get; }

    /// <summary>The 64 bytes the game hands the driver: 16 little-endian words of the screen mask, then 16 of the cursor mask.</summary>
    public static MouseCursorMask FromDriverBytes(ReadOnlySpan<byte> bytes, int hotX, int hotY)
    {
        if (bytes.Length != Size * 4)
        {
            throw new ArgumentException($"A cursor mask is {Size * 4} bytes.", nameof(bytes));
        }

        var screen = new ushort[Size];
        var cursor = new ushort[Size];
        for (var row = 0; row < Size; row++)
        {
            screen[row] = (ushort)(bytes[row * 2] | (bytes[(row * 2) + 1] << 8));
            cursor[row] = (ushort)(bytes[(Size + row) * 2] | (bytes[((Size + row) * 2) + 1] << 8));
        }

        return new MouseCursorMask(screen, cursor, hotX, hotY);
    }

    /// <summary>
    /// The colour index the cursor leaves at a pixel of the cursor's square, given the index there; <paramref name="allBits"/> is the
    /// index with every bit set (15 for 16 colours).
    /// </summary>
    public byte Apply(int column, int row, byte index, byte allBits)
    {
        var bit = 1 << (Size - 1 - column);
        var kept = (screen[row] & bit) != 0 ? index : (byte)0;
        return (cursor[row] & bit) != 0 ? (byte)(kept ^ allBits) : kept;
    }

    /// <summary>Whether the cursor changes the pixel at this place in its square (a transparent pixel is AND 1, XOR 0).</summary>
    public bool Covers(int column, int row)
    {
        var bit = 1 << (Size - 1 - column);
        return (screen[row] & bit) == 0 || (cursor[row] & bit) != 0;
    }
}
