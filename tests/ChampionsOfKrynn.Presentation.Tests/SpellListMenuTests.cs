using ChampionsOfKrynn.Presentation.Characters;
using ModernGoldBox.Presentation;
using ModernGoldBox.Presentation.Menus;

namespace ChampionsOfKrynn.Presentation.Tests;

// viewchar.pas:SpellMenu's list on the shared vertical menu (magic.pas:SpellSelection, MenuVertical 1,5,38,22).
public sealed class SpellListMenuTests
{
    private const char Escape = (char)27;

    [Fact]
    public void AClickOnExitLeavesTheList()
    {
        var (menu, canvas) = Open();

        Assert.True(menu.PressClick(canvas, 1, 24));
    }

    [Theory]
    [InlineData('E')]
    [InlineData(Escape)]
    public void ExitAndEscapeLeaveTheList(char key)
    {
        var (menu, canvas) = Open();

        Assert.True(menu.PressKey(canvas, key, false));
    }

    [Fact]
    public void AnArrowKeyMovesInTheListAndStays()
    {
        var (menu, canvas) = Open();

        Assert.False(menu.PressKey(canvas, (char)80, true));
    }

    private static (SpellListMenu, IndexedCanvas) Open()
    {
        var canvas = new IndexedCanvas(320, 200);
        var menu = new SpellListMenu(new CanvasText(new byte[CanvasText.GlyphCount * 8]));
        menu.Open(canvas, "Hero", 11, "Spells in Memory",
            [new VerticalMenuRow("1st Level", true), new VerticalMenuRow("  Bless"), new VerticalMenuRow("  Command")]);
        return (menu, canvas);
    }
}
