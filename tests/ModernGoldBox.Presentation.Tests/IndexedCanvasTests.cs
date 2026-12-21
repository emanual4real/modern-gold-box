using ModernGoldBox.Presentation;

namespace ModernGoldBox.Presentation.Tests;

public sealed class IndexedCanvasTests
{
    [Fact]
    public void FillIsClippedToTheCanvas()
    {
        var canvas = new IndexedCanvas(4, 3);

        canvas.Fill(-1, 1, 3, 5, 9);

        Assert.Equal(9, canvas[0, 1]);
        Assert.Equal(9, canvas[1, 2]);
        Assert.Equal(0, canvas[2, 1]);
        Assert.Equal(0, canvas[0, 0]);
    }

    [Fact]
    public void DrawKeepsWhatLiesUnderTheTransparentColor()
    {
        var canvas = new IndexedCanvas(3, 1);
        canvas.Fill(0, 0, 3, 1, 5);

        canvas.Draw([1, 13, 2], 3, 1, 0, 0, transparent: 13);

        Assert.Equal([1, 5, 2], canvas.Pixels);
    }

    [Fact]
    public void DrawClipsOnEveryEdge()
    {
        var canvas = new IndexedCanvas(2, 2);

        canvas.Draw([1, 2, 3, 4], 2, 2, 1, 1);

        Assert.Equal([0, 0, 0, 1], canvas.Pixels);
    }
}
