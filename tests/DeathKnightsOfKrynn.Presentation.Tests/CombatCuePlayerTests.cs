using DeathKnightsOfKrynn.Core.Combat;
using DeathKnightsOfKrynn.Presentation;
using ModernGoldBox.Presentation;

namespace DeathKnightsOfKrynn.Presentation.Tests;

public sealed class CombatCuePlayerTests
{
    // magic.pas:2813-2815 and 1079-1081 (DKK): "Spell:" and the name are printed on row 23 of a cleared row, and cleared when the spell is done.
    [Fact]
    public void TheSpellLineIsOnRow23UntilTheSpellIsDone()
    {
        var font = new byte[CanvasText.GlyphCount * 8];
        Array.Fill(font, (byte)0xFF);
        var text = new CanvasText(font);
        var player = new CombatCuePlayer(text, new PartyPanel(text), null!);
        var canvas = new IndexedCanvas(320, 200);

        player.Queue([new CombatCue(null, "Spell: Shield", false, false, false), new CombatCue(null, string.Empty, false, false, true), new CombatCue(null, string.Empty, false, false, false, Clear: true)]);
        player.Advance(canvas, null!, 0);
        Assert.True(RowDrawn(canvas, 23));
        Assert.False(RowDrawn(canvas, 24));

        player.Advance(canvas, null!, 10_000);
        Assert.False(RowDrawn(canvas, 23));
    }

    // charhlp.pas:1001-1007 (DKK) PrintBottomLine: the text is on row 24 for the text delay, then cleared.
    [Fact]
    public void ABottomLineIsClearedAfterTheTextDelay()
    {
        var font = new byte[CanvasText.GlyphCount * 8];
        Array.Fill(font, (byte)0xFF);
        var text = new CanvasText(font);
        var player = new CombatCuePlayer(text, new PartyPanel(text), null!);
        var canvas = new IndexedCanvas(320, 200);

        player.Queue([new CombatCue(null, "escape is blocked", false, false, true, BottomLine: true)]);
        player.Advance(canvas, null!, 0);
        Assert.True(RowDrawn(canvas, 24));

        player.Advance(canvas, null!, 10_000);
        Assert.False(RowDrawn(canvas, 24));
    }

    // cbtacts.pas:724-725 (DKK): a turned creature's panel is drawn, and nothing waits on it.
    [Fact]
    public void APanelCueDrawsThatCreaturesPanel()
    {
        var text = new CanvasText(new byte[CanvasText.GlyphCount * 8]);
        var player = new CombatCuePlayer(text, new PartyPanel(text), null!);
        var shown = new List<RoundCreature>();
        player.ShowPanel = (_, creature) => shown.Add(creature);
        var skeleton = new RoundCreature(null!);

        player.Queue([new CombatCue(skeleton, string.Empty, false, false, false, Panel: true)]);
        player.Advance(new IndexedCanvas(320, 200), null!, 0);

        Assert.Same(skeleton, Assert.Single(shown));
        Assert.False(player.Busy);
    }

    private static bool RowDrawn(IndexedCanvas canvas, int row)
    {
        for (var y = row * 8; y < (row + 1) * 8; y++)
        {
            for (var x = 0; x < 320; x++)
            {
                if (canvas.Pixels[y * 320 + x] != 0)
                {
                    return true;
                }
            }
        }
        return false;
    }
}
