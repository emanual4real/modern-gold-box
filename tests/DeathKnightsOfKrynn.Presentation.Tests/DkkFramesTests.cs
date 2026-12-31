using DeathKnightsOfKrynn.Presentation;
using ModernGoldBox.Presentation;

namespace DeathKnightsOfKrynn.Presentation.Tests;

public sealed class DkkFramesTests
{
    // Symbol 256 + n of the test set is 8x8 pixels of color n + 1, as the test picture packs it into a nibble pair (a byte of
    // color << 4 | color); past 15 the byte wraps, and the first pixel shows the high nibble of what is left.
    private static int Shown(int tile) => ((tile + 1 << 4 | tile + 1) & 0xFF) >> 4;

    private static int Cell(IndexedCanvas canvas, int column, int row) => canvas[column * 8, row * 8];

    // border.pas:DrawWindowFrame 52-58, gdconsts.pas:borderTopRow: the three moons' phases + 21, + 13 and + 17 at columns 8, 19, 30.
    [Fact]
    public void TheTopRowShowsTheMoonPhases()
    {
        var canvas = new IndexedCanvas(320, 200);

        new DkkFrames(DkkViewRendererTests.Graphics()).DrawWindowFrame(canvas, DkkFrames.WindowLayout.Full, [0, 1, 2]);

        Assert.Equal(Shown(21), Cell(canvas, 8, 0));
        Assert.Equal(Shown(13 + 1), Cell(canvas, 19, 0));
        Assert.Equal(Shown(17 + 2), Cell(canvas, 30, 0));
    }

    // gametime.pas:ClockDisplay 43-48: a changed phase redraws the moons' symbols in the border, and nothing else.
    [Fact]
    public void AChangedPhaseRedrawsTheMoonsInTheBorder()
    {
        var frames = new DkkFrames(DkkViewRendererTests.Graphics());
        var watch = new MoonWatch(frames);
        var canvas = new IndexedCanvas(320, 200);
        frames.DrawWindowFrame(canvas, DkkFrames.WindowLayout.Full, [0, 0, 0]);
        var expected = new IndexedCanvas(320, 200);
        frames.DrawWindowFrame(expected, DkkFrames.WindowLayout.Full, [1, 2, 3]);

        watch.Update(canvas, [0, 0, 0]);
        watch.Update(canvas, [1, 2, 3]);

        Assert.Equal(expected.Pixels.ToArray(), canvas.Pixels.ToArray());
    }

    // border.pas:DrawWindowFrame 44-47: layout 1 has its bottom row at row 22 and clears everything, layout 0 puts it at 23.
    [Fact]
    public void TheBottomRowDependsOnTheLayout()
    {
        var frames = new DkkFrames(DkkViewRendererTests.Graphics());
        var full = new IndexedCanvas(320, 200);
        var whole = new IndexedCanvas(320, 200);

        frames.DrawWindowFrame(full, DkkFrames.WindowLayout.Full, [0, 0, 0]);
        whole.Fill(0, 0, 320, 200, 9);
        frames.DrawWindowFrame(whole, DkkFrames.WindowLayout.WholeScreen, [0, 0, 0]);

        Assert.Equal(2 + 1, Cell(full, 0, 23));
        Assert.Equal(2 + 1, Cell(whole, 0, 22));
        Assert.Equal(0, Cell(whole, 5, 23));
    }

    // border.pas:DrawWindowFrame 44-46 (layout 2): only rows 1..16 are cleared; what is below stays.
    [Fact]
    public void TheMemorizeFrameLeavesTheRowsBelowTheRule()
    {
        var canvas = new IndexedCanvas(320, 200);
        canvas.Fill(0, 0, 320, 200, 9);

        new DkkFrames(DkkViewRendererTests.Graphics()).DrawMemorizeFrame(canvas, [0, 0, 0]);

        Assert.Equal(0, Cell(canvas, 5, 5));
        Assert.Equal(9, Cell(canvas, 5, 18));
        Assert.Equal(4 + 1, Cell(canvas, 5, 16));
    }

    // border.pas:DrawCombatFrame 102-113: column 22 is the dual pane column (symbols 8, 7.., 9).
    [Fact]
    public void TheCombatFrameHasAPaneColumn()
    {
        var canvas = new IndexedCanvas(320, 200);

        new DkkFrames(DkkViewRendererTests.Graphics()).DrawCombatFrame(canvas, [0, 0, 0]);

        Assert.Equal(8 + 1, Cell(canvas, 22, 0));
        Assert.Equal(7 + 1, Cell(canvas, 22, 10));
        Assert.Equal(9 + 1, Cell(canvas, 22, 22));
    }

    // border.pas:DrawCharSheetFrame 150-165: rules across rows 8, 16 and 20, and the middle column from row 8 to 20.
    [Fact]
    public void TheCharacterSheetHasItsRulesAndMiddleColumn()
    {
        var canvas = new IndexedCanvas(320, 200);

        new DkkFrames(DkkViewRendererTests.Graphics()).DrawCharSheetFrame(canvas, [0, 0, 0]);

        Assert.Equal(260 - 256 + 1, Cell(canvas, 5, 8));
        Assert.Equal(260 - 256 + 1, Cell(canvas, 5, 20));
        Assert.Equal(8 + 1, Cell(canvas, 19, 8));
        Assert.Equal(9 + 1, Cell(canvas, 19, 20));
        Assert.Equal(10 + 1, Cell(canvas, 0, 8));
        Assert.Equal(11 + 1, Cell(canvas, 39, 8));
        Assert.Equal(7 + 1, Cell(canvas, 0, 22));
    }
}
