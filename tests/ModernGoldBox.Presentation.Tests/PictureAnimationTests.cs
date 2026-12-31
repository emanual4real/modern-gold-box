using ModernGoldBox.Formats;
using ModernGoldBox.Presentation;

namespace ModernGoldBox.Presentation.Tests;

/// <summary>DKK menucore.pas:526-545 and eclvm.pas:1376-1384.</summary>
public sealed class PictureAnimationTests
{
    private readonly IndexedCanvas canvas = new(320, 200);
    private readonly PictureAnimation animation = new();

    // Frame n is filled with colour n + 1, so the canvas tells which frame is drawn.
    private static DaxPicture Picture(params long[] durations) =>
        new(1, 1, 0, 0, durations.Select((_, n) => Enumerable.Repeat((byte)(n + 1), 8).ToArray()).ToArray(), durations);

    private int Shown(DaxPicture? picture, double elapsed)
    {
        animation.Advance(canvas, picture, 0, 0, elapsed);
        return canvas.Pixels[0];
    }

    // menucore.pas:534-538: a frame lasts duration x 10 hundredths of a second, and the last is followed by the first.
    [Fact]
    public void AFrameFollowsAfterItsDurationInTenthsOfASecond()
    {
        var picture = Picture(3, 2);

        Assert.Equal(1, Shown(picture, 0));
        Assert.Equal(1, Shown(picture, 299));
        Assert.Equal(2, Shown(picture, 1));
        Assert.Equal(2, Shown(picture, 199));
        Assert.Equal(1, Shown(picture, 1));
    }

    // menucore.pas:526-531: a menu that starts to wait draws the frame the last one ended on.
    [Fact]
    public void TheNextMenuGoesOnAtTheCurrentFrame()
    {
        var picture = Picture(1, 1, 1);
        Shown(picture, 0);
        Shown(picture, 100);
        Shown(null, 0);
        canvas.Pixels[0] = 0;

        Assert.Equal(2, Shown(picture, 0));
    }

    // menucore.pas:542-543.
    [Fact]
    public void AFrameOfDuration99EndsThePlaying()
    {
        var picture = Picture(1, 99);
        Shown(picture, 0);

        Assert.Equal(2, Shown(picture, 100));
        Assert.Equal(2, Shown(picture, 100_000));
    }

    // portrait.pas:FreeAnimation: the picture starts over.
    [Fact]
    public void AFreedPictureStartsAtItsFirstFrame()
    {
        var picture = Picture(1, 1);
        Shown(picture, 0);
        Shown(picture, 100);

        animation.Free();

        Assert.Equal(1, Shown(picture, 0));
    }

    // eclvm.pas:1378-1383: the current frame is drawn, then the index moves; after a load it is the first.
    [Fact]
    public void AScriptStepDrawsTheCurrentFrameBeforeMovingOn()
    {
        var picture = Picture(1, 1);
        var drawn = new List<int>();
        for (var step = 0; step < 3; step++)
        {
            animation.Step(canvas, picture, 0, 0);
            drawn.Add(canvas.Pixels[0]);
        }

        Assert.Equal([1, 2, 1], drawn);
    }
}
