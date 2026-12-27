using ModernGoldBox.Presentation.Menus;

namespace ModernGoldBox.Presentation.Tests;

// chargen.pas:CustomizeIcon (CoK 1296-1491, DKK 1331-1606), gdconsts.pas iconMenus.
public sealed class IconEditorTests
{
    private const char Escape = (char)27;

    private static readonly IconLook Start = new(0, 0, 1, [0x91, 0xA2, 0xB3, 0xC4, 0xE6, 0xF7]);

    [Fact]
    public void ExitAsksAndStartsOnYes()
    {
        var (editor, canvas, _) = Open();

        Assert.Null(Press(editor, canvas, "E"));
        var look = Press(editor, canvas, "\r");

        Assert.Equivalent(Start, look);
        Assert.False(editor.IsOpen);
    }

    [Fact]
    public void NextAndPrevStepTheHeadAndWrapAndExitUndoes()
    {
        var (editor, canvas, art) = Open();

        Press(editor, canvas, "PHP");
        Assert.Equal(13, art.Last.Head);
        Press(editor, canvas, "N");
        Assert.Equal(0, art.Last.Head);
        Press(editor, canvas, "NE");

        Assert.Equal(0, art.Last.Head);
    }

    [Fact]
    public void KeptPartsSizeAndColorsAreReturned()
    {
        var (editor, canvas, _) = Open();

        // Weapon back one; the first color of the weapon up one; the tall size.
        Press(editor, canvas, "PWPKE");
        Press(editor, canvas, "1WNKE");
        Press(editor, canvas, "SLK");
        var look = Press(editor, canvas, "EY");

        Assert.NotNull(look);
        Assert.Equal(31, look.Body);
        Assert.Equal(2, look.Size);
        Assert.Equal(0xF8, look.Colors[5]);
    }

    [Fact]
    public void EscapeUndoesASubmenuAndAtTheTopAsks()
    {
        var (editor, canvas, art) = Open();

        Press(editor, canvas, "PHN");
        Press(editor, canvas, Escape.ToString());
        Assert.Equal(0, art.Last.Head);
        Press(editor, canvas, Escape.ToString());
        Press(editor, canvas, Escape.ToString());
        // The question takes Yes or No only.
        Assert.Null(Press(editor, canvas, Escape.ToString()));

        Assert.NotNull(Press(editor, canvas, "Y"));
    }

    // chargen.pas: a new round draws the icon as kept in the "old" row.
    [Fact]
    public void AnsweringNoShowsTheKeptIconAsTheOldOne()
    {
        var (editor, canvas, art) = Open();

        Press(editor, canvas, "PHNKEE");
        art.Loaded.Clear();
        Press(editor, canvas, "N");

        Assert.True(editor.IsOpen);
        Assert.All(art.Loaded, loaded => Assert.Equal(1, loaded.Head));
        Assert.Equal(2, art.Loaded.Count);
    }

    [Fact]
    public void ClicksChooseAndAClickBesideTheWordsDoesNothing()
    {
        var (editor, canvas, _) = Open();
        var context = new MenuClickContext { Interface = InterfaceState.MainMenu };

        // "Parts 1st-color 2nd-color Size Exit": Exit starts at column 31.
        Assert.Null(editor.PressClick(canvas, 39, 24, context));
        Assert.Null(editor.PressClick(canvas, 31, 24, context));
        // "Is this icon ok? Yes No".
        Assert.Null(editor.PressClick(canvas, 39, 24, context));
        Assert.NotNull(editor.PressClick(canvas, IconEditor.OkQuery.Length, 24, context));
    }

    private static IconLook? Press(IconEditor editor, IndexedCanvas canvas, string keys)
    {
        IconLook? look = null;
        foreach (var key in keys)
        {
            look = editor.PressKey(canvas, key, false);
        }
        return look;
    }

    private static (IconEditor, IndexedCanvas, FakeArt) Open()
    {
        var canvas = new IndexedCanvas(320, 200);
        var text = new CanvasText(new byte[CanvasText.GlyphCount * 8]);
        var art = new FakeArt();
        var editor = new IconEditor(text, new HorizontalMenuView(text, new HorizontalMenu()) { HighlightColor = 15 }, art);
        editor.Begin(canvas, Start);
        return (editor, canvas, art);
    }

    private sealed class FakeArt : IIconEditorArt
    {
        public List<(byte Head, byte Body, byte Size)> Loaded { get; } = [];

        public (byte Head, byte Body, byte Size) Last => Loaded[^1];

        public byte MaximumHead => 13;

        public byte MaximumBody => 31;

        public IconImage[]? LoadIcon(byte head, byte body, byte size, IReadOnlyList<byte> colors)
        {
            Loaded.Add((head, body, size));
            return null;
        }

        public IconImage? LoadBacking() => null;
    }
}
