using DeathKnightsOfKrynn.Presentation;
using ModernGoldBox.Formats;
using ModernGoldBox.Presentation;

namespace DeathKnightsOfKrynn.Presentation.Tests;

// intro.pas:Introduction (63-93), DelayOrKey (22-29) and Credits (41-60).
public sealed class IntroSequenceTests
{
    private static readonly List<byte> Loaded = [];

    // Picture n is solid color n + 4, 8 pixels wide and 16 tall (a third of the full pictures' height is enough to see where it lands).
    private static DaxPicture Title(byte id)
    {
        Loaded.Add(id);
        return new DaxPicture(16, 1, 0, 0, [Enumerable.Repeat((byte)(id + 4), 8 * 16).ToArray()]);
    }

    private static (IntroSequence Intro, IndexedCanvas Canvas) Start()
    {
        Loaded.Clear();
        var canvas = new IndexedCanvas(320, 200);
        var font = new byte[CanvasText.GlyphCount * 8];
        var intro = new IntroSequence(Title, new CanvasText(font), new DkkFrames(DkkViewRendererTests.Graphics()));
        intro.Start(canvas);
        return (intro, canvas);
    }

    [Fact]
    public void ItStartsWithTitlePictureOneAtTheTopLeft()
    {
        var (intro, canvas) = Start();

        Assert.Equal(IntroStep.Pictures, intro.Step);
        Assert.Equal([1], Loaded);
        Assert.Equal(5, canvas[0, 0]);
    }

    [Fact]
    public void ThePicturesAreHeldFiveFiveFiveAndTwentySeconds()
    {
        var (intro, canvas) = Start();

        intro.Advance(canvas, 4_999, false);
        Assert.Equal([1], Loaded);
        intro.Advance(canvas, 1, false);
        Assert.Equal([1, 2], Loaded);
        intro.Advance(canvas, 5_000, false);
        Assert.Equal([1, 2, 3], Loaded);
        intro.Advance(canvas, 5_000, false);
        Assert.Equal([1, 2, 3, 4], Loaded);
        intro.Advance(canvas, 19_999, false);
        Assert.Equal(IntroStep.Pictures, intro.Step);
        intro.Advance(canvas, 1, false);
        Assert.Equal(IntroStep.Credits, intro.Step);
    }

    [Fact]
    public void ThePicturesThreeAndFourAreDrawnFromRowElevenOverWhatIsThere()
    {
        var (intro, canvas) = Start();
        intro.Advance(canvas, 5_000, false);
        Assert.Equal(6, canvas[0, 0]);

        intro.Advance(canvas, 5_000, false);

        Assert.Equal(6, canvas[0, 0]);
        Assert.Equal(7, canvas[0, 11 * 8]);
    }

    [Fact]
    public void TheSecondPictureClearsTheScreenFirst()
    {
        var (intro, canvas) = Start();
        canvas.Fill(100, 100, 8, 8, 9);

        intro.Advance(canvas, 5_000, false);

        Assert.Equal(0, canvas[100, 100]);
    }

    [Fact]
    public void AKeyDuringAPictureSkipsToTheCredits()
    {
        var (intro, canvas) = Start();

        var finished = intro.Advance(canvas, 100, true);

        Assert.False(finished);
        Assert.Equal(IntroStep.Credits, intro.Step);
        Assert.Equal([1], Loaded);
    }

    [Fact]
    public void TheCreditsWaitForAKeyAndThenTheIntroductionIsOver()
    {
        var (intro, canvas) = Start();
        intro.Advance(canvas, 100, true);

        Assert.False(intro.Advance(canvas, 600_000, false));
        Assert.True(intro.Advance(canvas, 16, true));

        Assert.Equal(IntroStep.Done, intro.Step);
        Assert.All(canvas.Pixels, pixel => Assert.Equal(0, pixel));
    }

    [Fact]
    public void AMissingTitlePictureLeavesTheScreenBlankAndTheSequenceGoesOn()
    {
        var canvas = new IndexedCanvas(320, 200);
        var intro = new IntroSequence(_ => null, new CanvasText(new byte[CanvasText.GlyphCount * 8]), new DkkFrames(DkkViewRendererTests.Graphics()));

        intro.Start(canvas);
        intro.Advance(canvas, 5_000, false);

        Assert.Equal(IntroStep.Pictures, intro.Step);
        Assert.All(canvas.Pixels, pixel => Assert.Equal(0, pixel));
    }
}
