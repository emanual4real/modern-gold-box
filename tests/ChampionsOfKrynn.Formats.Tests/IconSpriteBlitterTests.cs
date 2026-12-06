using ChampionsOfKrynn.Formats.Presentation;

namespace ChampionsOfKrynn.Formats.Tests;

public sealed class IconSpriteBlitterTests
{
    [Fact]
    public void DrawsSelectedFrameAtThreeCharacterCellsPerMapCell()
    {
        var first = Picture([1, 1, 1, 1, 1, 1, 1, 1]);
        var second = Picture([2, 0, 3, 0, 4, 0, 5, 0]);
        var destination = new byte[48 * 25];

        new IconSpriteBlitter().Draw(
            first,
            second,
            destination,
            48,
            25,
            mapColumn: 1,
            mapRow: 1,
            facing: 0,
            frame: 1);

        Assert.Equal(2, destination[24 * 48 + 24]);
        Assert.Equal(0, destination[24 * 48 + 25]);
        Assert.Equal(3, destination[24 * 48 + 26]);
        Assert.Equal(5, destination[24 * 48 + 30]);
    }

    [Fact]
    public void MirrorsFacingsPastSoutheast()
    {
        var frame = Picture([1, 2, 3, 4, 5, 6, 7, 8]);
        var destination = new byte[8];

        new IconSpriteBlitter().Draw(
            frame,
            frame,
            destination,
            8,
            1,
            0,
            0,
            facing: 5,
            frame: 0);

        Assert.Equal(
            new byte[] { 8, 7, 6, 5, 4, 3, 2, 1 },
            destination);
    }

    private static DaxPicture Picture(byte[] pixels) =>
        new(1, checked(pixels.Length / 8), 0, 0, [pixels]);
}
