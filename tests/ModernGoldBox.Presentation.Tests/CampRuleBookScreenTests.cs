using ModernGoldBox.Presentation;

namespace ModernGoldBox.Presentation.Tests;

// CoK camp.pas:140-166, DKK 146-164: the question in light green at columns 3 and 19; the reply line "Enter " in yellow, the typed letters in white.
public sealed class CampRuleBookScreenTests
{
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
    public void TheQuestionIsLightGreenFromColumnThree()
    {
        var canvas = new IndexedCanvas(320, 200);

        CampRuleBookScreen.DrawQuestion(canvas, Text(), 7, "HEADING", " (rule book, page 12)?");

        Assert.Equal(10, canvas[3 * 8, 2 * 8]);
        Assert.Equal(10, canvas[19 * 8, 2 * 8]);
        Assert.Equal(10, canvas[3 * 8, 8 * 8]);
    }

    [Fact]
    public void TheReplyFollowsTheQueryAfterTheSourcesGap()
    {
        var canvas = new IndexedCanvas(320, 200);

        CampRuleBookScreen.DrawReply(canvas, Text(), "AB");

        Assert.Equal(14, canvas[0, 24 * 8]);
        Assert.Equal(15, canvas[7 * 8, 24 * 8]);
        Assert.Equal(15, canvas[8 * 8, 24 * 8]);
    }
}
