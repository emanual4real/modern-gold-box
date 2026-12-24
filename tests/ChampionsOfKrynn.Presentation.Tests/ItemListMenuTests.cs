using ChampionsOfKrynn.Presentation.Characters;
using ModernGoldBox.Presentation;

namespace ChampionsOfKrynn.Presentation.Tests;

// viewchar.pas:UseItemMenu's MenuVertical on the shared vertical menu (CoK 454-570; DKK 417-563).
public sealed class ItemListMenuTests
{
    private static readonly string[] Rows = [" Yes  1 Sword", " No   2 Shield", " No   3 Dagger"];
    private static readonly string[] Words = ["Ready", "Trade", "Drop"];

    private static (ItemListMenu Menu, IndexedCanvas Canvas) Open(int index = 0)
    {
        var canvas = new IndexedCanvas(320, 200);
        var menu = new ItemListMenu(new CanvasText(new byte[CanvasText.GlyphCount * 8]));
        menu.Open(canvas, Rows, Words, 0, index);
        return (menu, canvas);
    }

    [Fact]
    public void AnInitialChoosesTheWordForTheCursorItem()
    {
        var (menu, canvas) = Open(1);

        var result = menu.PressKey(canvas, 'D', false);

        Assert.NotNull(result);
        Assert.Equal(2, result.Key);
        Assert.Equal(1, result.Row);
    }

    [Fact]
    public void DownMovesTheCursorAndEnterChoosesTheFirstWord()
    {
        var (menu, canvas) = Open();

        Assert.Null(menu.PressKey(canvas, (char)80, true));
        var result = menu.PressKey(canvas, '\r', false);

        Assert.Equal(0, result!.Key);
        Assert.Equal(1, result.Row);
    }

    [Fact]
    public void EscapeAnswersWithNoRow()
    {
        var (menu, canvas) = Open();

        var result = menu.PressKey(canvas, (char)27, true);

        Assert.NotNull(result);
        Assert.Null(result.Row);
    }

    // DKK viewchar.pas:440-446, 458-462 (savedChoice): the menu opens on the word last used.
    [Fact]
    public void TheMenuOpensOnTheWordLastUsed()
    {
        var (menu, canvas) = Open();
        Assert.Equal(1, menu.PressKey(canvas, 'T', false)!.Key);

        menu.Open(canvas, Rows, Words, 0, 0);

        Assert.Equal(1, menu.PressKey(canvas, '\r', false)!.Key);
    }
}
