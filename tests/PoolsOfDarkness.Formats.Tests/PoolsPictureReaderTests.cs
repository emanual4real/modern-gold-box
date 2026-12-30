using PoolsOfDarkness.Formats.Graphics;

namespace PoolsOfDarkness.Formats.Tests;

/// <summary>Synthetic entries laid out as the loaders at 11c3:00b9 and ovl29 entry 2 read them.</summary>
public sealed class PoolsPictureReaderTests
{
    [Fact]
    public void AStillPictureHasAPaletteSliceAndUnpackedFrames()
    {
        var first = Enumerable.Range(0, 8).Select(i => (byte)i).ToArray();
        var second = Enumerable.Range(8, 8).Select(i => (byte)i).ToArray();

        var picture = PoolsPictureReader.ReadStill(
            [1, 1, 3, 0, 4, 0, 2, 0, 16, 1, /* palette */ 1, 2, 3, 4, 5, 6, /* table */ 0xAB, /* skipped */ 9, 9, 9, 9, .. first, .. second]);

        Assert.Equal((1, 8, 3, 4, 16, 2), (picture.Height, picture.Width, picture.OriginX, picture.OriginY, picture.FirstColor, picture.ColorCount));
        Assert.Equal([1, 2, 3, 4, 5, 6], picture.Palette);
        Assert.Equal([0xAB], picture.ColorTable);
        Assert.Equal([first, second], picture.Frames);
    }

    [Fact]
    public void TheWallSymbolPaletteSkipsThirtyTwoBytes()
    {
        byte[] pixels = [7, 7, 7, 7, 7, 7, 7, 7];

        var picture = PoolsPictureReader.ReadStill(
            [1, 1, 0, 0, 0, 0, 1, 0, 32, 111, .. new byte[112 * 3], .. new byte[56], .. new byte[32], .. pixels]);

        Assert.Equal(pixels, picture.Frames.Single());
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    public void AStillPictureMustEndWithItsLastFrame(int extra)
    {
        byte[] entry = [1, 1, 0, 0, 0, 0, 1, 0, 0, 0, 1, 2, 3, 0, 0, 0, 0, .. new byte[8 + extra]];

        Assert.Throws<InvalidDataException>(() => PoolsPictureReader.ReadStill(entry));
    }

    [Fact]
    public void AnimationFramesAreUnpackedAndXoredWithTheKeyFrame()
    {
        // Key frame 1 is eight literal bytes; frame 0 is one run of 257 - 0xF9 = 8 bytes.
        byte[] key = [7, 0, 1, 2, 3, 4, 5, 6, 7];
        byte[] run = [0xF9, 0x10];

        var animation = PoolsPictureReader.ReadAnimation(Animation(1, 0, run, key));

        Assert.Equal([0, 1, 2, 3, 4, 5, 6, 7], animation.Picture.Frames[1]);
        Assert.Equal([0x10, 0x11, 0x12, 0x13, 0x14, 0x15, 0x16, 0x17], animation.Picture.Frames[0]);
        Assert.Equal((1, 0), (animation.KeyFrame, animation.RepeatFrom));
        Assert.Equal([20, 21], animation.Delays);
        Assert.Equal((5, 2), (animation.Picture.FirstColor, animation.Picture.ColorCount));
    }

    [Theory]
    [InlineData(0xFA)] // seven pixels
    [InlineData(0xF8)] // nine pixels
    public void APackedFrameMustFillThePictureExactly(byte control)
    {
        Assert.Throws<InvalidDataException>(() => PoolsPictureReader.ReadAnimation(Animation(0, 0, [control, 1])));
    }

    [Fact]
    public void AKeyFrameOutsideTheAnimationIsRejected()
    {
        Assert.Throws<InvalidDataException>(() => PoolsPictureReader.ReadAnimation(Animation(1, 0, [0xF9, 0])));
    }

    [Fact]
    public void ATruncatedEntryIsRejected()
    {
        var entry = Animation(0, 0, [0xF9, 0]);

        for (var length = 0; length < entry.Length; length++)
        {
            Assert.Throws<InvalidDataException>(() => PoolsPictureReader.ReadAnimation(entry.AsSpan(0, length)));
        }
    }

    /// <summary>A picture one row high and one cell wide with two colors and the given packed frames.</summary>
    private static byte[] Animation(byte keyFrame, byte repeatFrom, params byte[][] packed) =>
    [
        1, 0, 1, 0, 0, 0, 0, 0, (byte)(packed.Length - 1), 5, 2,
        .. new byte[6], 0, 0, 0, 0, 0, keyFrame, repeatFrom,
        .. packed.SelectMany((frame, i) => new byte[] { (byte)frame.Length, 0, (byte)(20 + i) }),
        .. packed.SelectMany(frame => frame),
    ];
}
