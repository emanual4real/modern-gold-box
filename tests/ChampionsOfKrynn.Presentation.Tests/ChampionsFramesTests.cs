using ChampionsOfKrynn.Presentation.Frames;
using ModernGoldBox.Formats;
using ModernGoldBox.Presentation;
using Xunit;

namespace ChampionsOfKrynn.Presentation.Tests;

public sealed class ChampionsFramesTests
{
    [Fact]
    public void TheFramesShowTheSymbolsKeyColorBlack()
    {
        // 38 symbols of one 8x8 cell each, half magenta (the key color) and half light gray.
        var symbol = new byte[64];
        symbol.AsSpan(0, 32).Fill(13);
        symbol.AsSpan(32).Fill(7);
        var symbols = new DaxPicture(8, 1, 0, 0, [.. Enumerable.Repeat(symbol, 38)]);
        var frames = new ChampionsFrames(symbols);

        foreach (var draw in new Action<IndexedCanvas>[] { frames.DrawCombatFrame, frames.DrawTitleInset, frames.DrawCharacterSheetFrame })
        {
            var canvas = new IndexedCanvas(320, 200);
            draw(canvas);

            Assert.DoesNotContain((byte)13, canvas.Pixels);
            Assert.Equal(0, canvas[0, 0]);
            Assert.Equal(7, canvas[0, 7]);
        }
    }
}
