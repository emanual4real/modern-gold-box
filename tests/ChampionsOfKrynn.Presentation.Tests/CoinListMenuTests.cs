using ChampionsOfKrynn.Presentation.Characters;
using ModernGoldBox.Presentation;

namespace ChampionsOfKrynn.Presentation.Tests;

// viewchar.pas:DropMoneyMenu / TradeTreasureMenu's coin list on the shared vertical menu (CoK 915-1066; DKK 907-1080).
public sealed class CoinListMenuTests
{
    private static readonly string[] Rows = ["steel         120", "Gems           3"];

    private static (CoinListMenu Menu, IndexedCanvas Canvas) Open(int index = 0)
    {
        var canvas = new IndexedCanvas(320, 200);
        var menu = new CoinListMenu(new CanvasText(new byte[CanvasText.GlyphCount * 8]));
        menu.Open(canvas, Rows, index);
        return (menu, canvas);
    }

    [Fact]
    public void EnterChoosesTheCoinUnderTheCursor()
    {
        var (menu, canvas) = Open(1);

        var result = menu.PressKey(canvas, '\r', false);

        Assert.Equal(1, result!.Row);
        Assert.Equal(0, result.Key);
    }

    [Fact]
    public void EscapeAnswersWithNoRow()
    {
        var (menu, canvas) = Open();

        Assert.Null(menu.PressKey(canvas, (char)27, true)!.Row);
    }

    [Fact]
    public void AClickOnACoinMovesTheCursorThenChoosesIt()
    {
        var (menu, canvas) = Open();

        Assert.Null(menu.PressClick(canvas, CoinListMenu.Left + 1, CoinListMenu.Top + 1));
        Assert.Equal(1, menu.PressClick(canvas, CoinListMenu.Left + 1, CoinListMenu.Top + 1)!.Row);
    }
}
