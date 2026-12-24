using ModernGoldBox.Presentation.Menus;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Input;
using DeathKnightsOfKrynn.Presentation;
using ModernGoldBox.Presentation;

namespace DeathKnightsOfKrynn.Presentation.Tests;

// Expectations come from chargen.pas (DKK): CustomizeIcon 1331-1470 and the stepping of 1473-1530: Next and Prev step the head, the weapon or
// a color and wrap, Keep settles the value, Exit puts the saved one back; the size is Small (1) or Large (2); "is this icon ok?" ends it.
public sealed class IconEditorTests
{
    private static CanvasText Text() => new(Enumerable.Repeat((byte)0xFF, CanvasText.GlyphCount * 8).ToArray());

    private static (IconEditor Editor, IndexedCanvas Canvas) Open(byte head = 5, byte body = 7, byte size = 1, params byte[] colors)
    {
        var text = Text();
        var graphics = DkkViewRendererTests.Graphics();
        var editor = new IconEditor(text, new HorizontalMenuView(text, new HorizontalMenu()), graphics, new DkkFrames(graphics));
        var canvas = new IndexedCanvas(320, 200);
        editor.Begin(canvas, new Appearance(1, head, body, size, 0, colors.Length == 0 ? new byte[6] : colors), [0, 0, 0]);
        return (editor, canvas);
    }

    private static IconEditorResult? Keys(IconEditor editor, IndexedCanvas canvas, string keys)
    {
        IconEditorResult? result = null;
        foreach (var key in keys)
        {
            result = editor.PressKey(canvas, key, false) ?? result;
        }

        return result;
    }

    // Parts > Head > Next > Keep > Exit > Exit > Yes.
    [Fact]
    public void NextAndKeepStepTheHead()
    {
        var (editor, canvas) = Open(head: 5);

        var result = Keys(editor, canvas, "PHNKEEY");

        Assert.Equal(6, result!.Head);
        Assert.False(editor.IsOpen);
    }

    [Theory]
    [InlineData(13, 'N', 0)]
    [InlineData(0, 'P', 13)]
    public void TheHeadWrapsAtBothEnds(int start, char step, int expected)
    {
        var (editor, canvas) = Open(head: (byte)start);

        var result = Keys(editor, canvas, "PH" + step + "KEEY");

        Assert.Equal(expected, result!.Head);
    }

    // Exit in the step menu puts the saved head back.
    [Fact]
    public void ExitPutsTheSavedHeadBack()
    {
        var (editor, canvas) = Open(head: 5);

        var result = Keys(editor, canvas, "PHNNEEEY");

        Assert.Equal(5, result!.Head);
    }

    [Fact]
    public void TheWeaponStepsToItsOwnLimit()
    {
        var (editor, canvas) = Open(body: 31);

        var result = Keys(editor, canvas, "PWNKEEY");

        Assert.Equal(0, result!.Body);
    }

    // The size menu: Small, Large, Keep, Exit.
    [Fact]
    public void LargeKeptMakesTheIconLarge()
    {
        var (editor, canvas) = Open(size: 1);

        var result = Keys(editor, canvas, "SLKEY");

        Assert.Equal(2, result!.Size);
    }

    // Colors: the first color is the low nibble, the second the high one (chargen.pas:1500-1523).
    [Fact]
    public void TheFirstColorStepsTheLowNibbleAndTheSecondTheHighOne()
    {
        var (editor, canvas) = Open(colors: [0x12, 0, 0, 0, 0, 0]);

        // 1st-color > Body (slot 1, chargen.pas:1481) > Next > Keep; 2nd-color > Body > Next > Keep.
        var result = Keys(editor, canvas, "1BNKE2BNKEEY");

        Assert.Equal(0x23, result!.Colors[0]);
    }
}
