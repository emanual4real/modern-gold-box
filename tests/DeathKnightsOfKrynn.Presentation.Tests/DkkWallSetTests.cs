using DeathKnightsOfKrynn.Presentation;
using ModernGoldBox.Formats;
using ModernGoldBox.Presentation;

namespace DeathKnightsOfKrynn.Presentation.Tests;

// view3d.pas:LoadWallSet (DKK 444-500), sym8x8.pas:Load8x8Set and Put8x8Sym (DKK 14-58).
public sealed class DkkWallSetTests
{
    // view3d.pas:464-470: blocks 3 and 4 are on disk 2, so their walls, symbols and backdrop come from the files numbered 2.
    private static DkkGraphics Graphics(int entries)
    {
        var walls = new byte[entries * WallDefCodec.EntryLength];
        for (var at = 0; at < walls.Length; at++)
        {
            // Every cell of row r of entry e holds e * 10 + r + 1.
            walls[at] = (byte)(at / WallDefCodec.EntryLength * 10 + at / WallDefCodec.RowLength % WallDefCodec.RowsPerEntry + 1);
        }
        var files = new Dictionary<string, byte[]>
        {
            ["WALLDEF2.DAX"] = DkkViewRendererTests.Archive((4, walls)),
            // Symbol n is 8x8 pixels of color n + 1.
            ["8X8D2.DAX"] = DkkViewRendererTests.Archive((4, DkkViewRendererTests.Picture(8, 1, 14, frame => (byte)(frame + 1)))),
            ["BACK2.DAX"] = DkkViewRendererTests.Archive((4, DkkViewRendererTests.Picture(88, 11, 1, _ => 9))),
        };
        return new DkkGraphics(name => files[name]);
    }

    // view3d.pas:485-498: the entries go to the slot and the ones after it; a wall set in slot 0 brings its symbols, and each
    // brings its backdrop.
    [Fact]
    public void AWallSetFillsItsSlotAndTheOnesAfter()
    {
        var graphics = Graphics(2);

        graphics.LoadWallSet(4, 1);

        // Wall types count from 1, five to a slot.
        Assert.Equal(0, graphics.WallSymbol(1, 0));
        Assert.Equal(1, graphics.WallSymbol(6, 0));
        Assert.Equal(5, graphics.WallSymbol(10, 0));
        Assert.Equal(11, graphics.WallSymbol(11, 155));
        Assert.Equal(0, graphics.WallSymbol(16, 0));
        Assert.Equal(9, graphics.Backdrop!.Frames[0][0]);
    }

    // view3d.pas:453: a slot past 3 does nothing. Lines 475-482: a set that does not fit is a load error.
    [Fact]
    public void AWallSetMustFitItsSlot()
    {
        var graphics = Graphics(2);

        graphics.LoadWallSet(4, 4);
        Assert.Equal(0, graphics.WallSymbol(1, 0));
        Assert.Throws<InvalidDataException>(() => graphics.LoadWallSet(4, 3));
    }

    // sym8x8.pas:39-58: symbol 0, a symbol past the set and one in a set not loaded draw nothing; any other draws its frame
    // at the character cell.
    [Fact]
    public void ASymbolIsDrawnAtItsCell()
    {
        var graphics = Graphics(1);
        Assert.Null(graphics.Symbol(3));
        graphics.LoadWallSet(4, 0);
        var frames = new DkkFrames(graphics);
        var canvas = new IndexedCanvas(320, 200);

        frames.Put(canvas, 2, 3, 0);
        frames.Put(canvas, 2, 3, 200);
        Assert.All(canvas.Pixels.ToArray(), pixel => Assert.Equal(0, pixel));

        frames.Put(canvas, 2, 3, 3);
        Assert.Equal(64, canvas.Pixels.ToArray().Count(pixel => pixel == 4));
        Assert.Equal(4, canvas.Pixels[24 * 320 + 16]);
        Assert.Equal(4, canvas.Pixels[31 * 320 + 23]);
    }
}
