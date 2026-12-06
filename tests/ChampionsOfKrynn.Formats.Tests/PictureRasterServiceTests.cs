using ChampionsOfKrynn.Formats.Presentation;

namespace ChampionsOfKrynn.Formats.Tests;

public sealed class PictureRasterServiceTests
{
    [Fact]
    public void CreatesMaskAndClearsTransparentColor()
    {
        var picture = new DaxPicture(
            1,
            1,
            0,
            0,
            [[1, 13, 2, 13, 3, 4, 5, 6]]);

        var masked =
            new PictureRasterService().CreateMask(
                picture,
                0,
                13);

        Assert.Equal(
            [1, 0, 2, 0, 3, 4, 5, 6],
            masked.Pixels);
        Assert.Equal(
            [false, true, false, true, false, false,
             false, false],
            masked.Transparent);
    }

    [Fact]
    public void MirrorsAndClipsWhilePreservingBackground()
    {
        var service = new PictureRasterService();
        var picture = new DaxPicture(
            1,
            1,
            0,
            0,
            [[1, 2, 3, 4, 5, 6, 7, 8]]);
        var mirrored = service.MirrorHorizontally(
            picture,
            0);
        var mask = new PictureFrameMask(
            mirrored,
            [true, false, false, false, false, false,
             false, false]);
        var destination = new byte[4]
        {
            9, 9, 9, 9,
        };

        service.BlitClipped(
            destination,
            4,
            1,
            mask,
            8,
            1,
            -2,
            0,
            useMask: true);

        Assert.Equal(
            [6, 5, 4, 3],
            destination);
    }
}
