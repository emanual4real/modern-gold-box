using ModernGoldBox.Presentation;

namespace ModernGoldBox.Presentation.Tests;

public sealed class CanvasTextTests
{
    // textrend.pas:RenderChar (235-283): glyph = Ord(UpCase(ch)) mod 64; here glyph n has its top row set to n + 1 and the rest 0.
    private static CanvasText Text()
    {
        var font = new byte[CanvasText.GlyphCount * 8];
        for (var glyph = 0; glyph < CanvasText.GlyphCount; glyph++)
        {
            font[glyph * 8] = 0x80;
        }
        return new CanvasText(font);
    }

    [Fact]
    public void ALowerCaseLetterShowsTheGlyphOfItsUpperCase()
    {
        var canvas = new IndexedCanvas(320, 200);
        var text = Text();

        text.RenderChar(canvas, 1, 2, 7, 3, 1, 'a', true);

        // 'A' is 65, mod 64 = 1; the glyph's left top pixel is set, the next one is background.
        Assert.Equal(7, canvas[8, 16]);
        Assert.Equal(3, canvas[9, 16]);
        Assert.Equal(3, canvas[8, 17]);
    }

    [Fact]
    public void ACountRepeatsTheCellToTheRight()
    {
        var canvas = new IndexedCanvas(320, 200);

        Text().RenderChar(canvas, 0, 0, 5, 1, 3, 'x', true);

        Assert.Equal(5, canvas[16, 0]);
        Assert.Equal(1, canvas[1, 0]);
        Assert.Equal(0, canvas[24, 0]);
    }

    // textrend.pas:253: a column past 39 or a row past 24 draws nothing.
    [Fact]
    public void ACellOffTheScreenIsNotDrawn()
    {
        var canvas = new IndexedCanvas(320, 200);

        Text().RenderChar(canvas, 40, 0, 5, 1, 1, 'x', true);
        Text().RenderChar(canvas, 0, 25, 5, 1, 1, 'x', true);

        Assert.All(canvas.Pixels, pixel => Assert.Equal(0, pixel));
    }

    [Fact]
    public void ClearRectBlackensTheCornersToo()
    {
        var canvas = new IndexedCanvas(320, 200);
        canvas.Fill(0, 0, 320, 200, 9);

        CanvasText.ClearRect(canvas, 1, 1, 2, 2);

        Assert.Equal(0, canvas[8, 8]);
        Assert.Equal(0, canvas[23, 23]);
        Assert.Equal(9, canvas[24, 23]);
    }

    [Fact]
    public void RightAlignPadsInFront() => Assert.Equal("   ab", CanvasText.RightAlign("ab", 5));
}
