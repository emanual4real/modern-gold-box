using ChampionsOfKrynn.Presentation.Frames;
using ChampionsOfKrynn.Presentation.MainMenu;
using ModernGoldBox.Formats;
using ModernGoldBox.Presentation;

namespace ChampionsOfKrynn.Presentation.Tests;

// intro.pas:Introduction (89-135): what CoK gives the shared TitleSequence.
public sealed class ChampionsIntroTests
{
    // Picture n is solid color n, 8 pixels square.
    private static readonly DaxPicture[] Pictures = Enumerable.Range(1, 4)
        .Select(color => new DaxPicture(8, 1, 0, 0, [Enumerable.Repeat((byte)color, 64).ToArray()]))
        .ToArray();

    private static (TitleSequence Intro, IndexedCanvas Canvas) Start(IReadOnlyList<DaxPicture>? pictures)
    {
        var canvas = new IndexedCanvas(320, 200);
        var font = Enumerable.Repeat((byte)0xFF, CanvasText.GlyphCount * 8).ToArray();
        var intro = ChampionsIntro.Create(pictures, new CanvasText(font), new ChampionsFrames(null));
        intro.Start(canvas);
        return (intro, canvas);
    }

    [Fact]
    public void ThePicturesAreLaidOverOneAnotherAndHeldFiveTenAndTenSeconds()
    {
        var (intro, canvas) = Start(Pictures);
        Assert.Equal(1, canvas[0, 0]);

        intro.Advance(canvas, 5_000, false);
        Assert.Equal(2, canvas[0, 0]);
        Assert.Equal(3, canvas[5 * 8, 8]);

        intro.Advance(canvas, 10_000, false);
        Assert.Equal(2, canvas[0, 0]);
        Assert.Equal(4, canvas[0, 8]);
        Assert.Equal(3, canvas[5 * 8, 8]);

        intro.Advance(canvas, 9_999, false);
        Assert.Equal(TitleStep.Screens, intro.Step);
        intro.Advance(canvas, 1, false);
        Assert.Equal(TitleStep.Credits, intro.Step);
        Assert.Equal(5, canvas[5 * 8, 8]);
    }

    [Fact]
    public void WithoutTheTitleArtOneScreenSaysSo()
    {
        var (intro, canvas) = Start(null);
        Assert.Equal(14, canvas[2 * 8, 8 * 8]);

        intro.Advance(canvas, 5_000, false);

        Assert.Equal(TitleStep.Credits, intro.Step);
    }
}
