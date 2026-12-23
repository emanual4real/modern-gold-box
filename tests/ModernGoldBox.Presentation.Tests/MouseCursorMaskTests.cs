using ModernGoldBox.Presentation;

namespace ModernGoldBox.Presentation.Tests;

// INT 33h function 9: the screen (AND) mask, then the cursor (XOR) mask, 16 little-endian words each; leftmost pixel in bit 15.
public sealed class MouseCursorMaskTests
{
    private static MouseCursorMask Mask(ushort screenRow0, ushort cursorRow0)
    {
        var bytes = new byte[64];
        for (var row = 0; row < 16; row++)
        {
            bytes[row * 2] = 0xFF;
            bytes[(row * 2) + 1] = 0xFF;
        }
        bytes[0] = (byte)screenRow0;
        bytes[1] = (byte)(screenRow0 >> 8);
        bytes[32] = (byte)cursorRow0;
        bytes[33] = (byte)(cursorRow0 >> 8);
        return MouseCursorMask.FromDriverBytes(bytes, 2, 3);
    }

    [Fact]
    public void EachPixelIsTheScreenAndedThenXored()
    {
        // Columns 0-3: AND 0 XOR 0 (black), AND 0 XOR 1 (white), AND 1 XOR 0 (screen), AND 1 XOR 1 (inverted).
        var mask = Mask(0b0011_1111_1111_1111, 0b0101_0000_0000_0000);

        Assert.Equal(0, mask.Apply(0, 0, 9, 15));
        Assert.Equal(15, mask.Apply(1, 0, 9, 15));
        Assert.Equal(9, mask.Apply(2, 0, 9, 15));
        Assert.Equal(6, mask.Apply(3, 0, 9, 15));
        Assert.True(mask.Covers(0, 0));
        Assert.False(mask.Covers(2, 0));
        Assert.Equal((2, 3), (mask.HotX, mask.HotY));
    }

    [Fact]
    public void AMaskIsSixtyFourBytes() =>
        Assert.Throws<ArgumentException>(() => MouseCursorMask.FromDriverBytes(new byte[63], 0, 0));
}
