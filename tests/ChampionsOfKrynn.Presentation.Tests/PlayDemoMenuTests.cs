using ChampionsOfKrynn.Presentation.MainMenu;
using ModernGoldBox.Presentation;
using ModernGoldBox.Presentation.Menus;

namespace ChampionsOfKrynn.Presentation.Tests;

// fixmain.pas:100-105 and 143-147: the Play / Demo menu, on the shared menus (docs/krynn/dkk/compare/menucore.md).
public sealed class PlayDemoMenuTests
{
    private static CanvasText Text() => new(Enumerable.Repeat((byte)0xFF, CanvasText.GlyphCount * 8).ToArray());

    private static (HorizontalMenuView Menu, IndexedCanvas Canvas) Open(bool afterDemo = false)
    {
        var canvas = new IndexedCanvas(320, 200);
        return (PlayDemoMenu.Open(canvas, Text(), afterDemo), canvas);
    }

    // menucore.pas:186-215: the current word is drawn in reverse, so with a blank font its cells show the highlight color (15),
    // while the label and the other word leave the background (0).
    [Fact]
    public void TheCurrentWordIsReversedOnRow24()
    {
        var canvas = new IndexedCanvas(320, 200);
        PlayDemoMenu.Open(canvas, new CanvasText(new byte[CanvasText.GlyphCount * 8]));

        var wordsColumn = PlayDemoMenu.Query.Length;
        Assert.Equal(15, canvas[wordsColumn * 8, 24 * 8]);
        Assert.Equal(0, canvas[0, 24 * 8]);
        Assert.Equal(0, canvas[(wordsColumn + 5) * 8, 24 * 8]);
    }

    // fixmain.pas:101, 144: the menu after the demo spells the name with a capital O.
    [Fact]
    public void TheMenuAfterTheDemoHasItsOwnSpelling()
    {
        Assert.Equal("Champions of Krynn v1.2", PlayDemoMenu.Query);
        Assert.Equal("Champions Of Krynn v1.2", PlayDemoMenu.QueryAfterDemo);
    }

    [Theory]
    [InlineData('P', 0)]
    [InlineData('D', 1)]
    [InlineData('p', 0)]
    [InlineData('d', 1)]
    public void AHotkeyAnswersWithItsWordsOrdinal(char key, int expected)
    {
        var (menu, canvas) = Open();

        Assert.Equal((byte)expected, menu.PressKey(canvas, key, false));
    }

    [Fact]
    public void EnterTakesTheHighlightedWord()
    {
        var (menu, canvas) = Open();
        Assert.Equal((byte)0, menu.PressKey(canvas, '\r', false));

        var (afterDemo, afterCanvas) = Open(afterDemo: true);
        Assert.Equal((byte)1, afterDemo.PressKey(afterCanvas, '\r', false));
    }

    // MC-1 (decided 2026-12-24): Space does nothing.
    [Fact]
    public void SpaceDoesNothing()
    {
        var (menu, canvas) = Open();

        Assert.Null(menu.PressKey(canvas, ' ', false));
        Assert.True(menu.IsOpen);
    }

    // MC-8 (decided 2026-12-24): Up and Down no longer move the highlight. As in the source (menucore.pas:272-278 and 262-266), any
    // extended key other than Left and Right ends the menu with its scan code, which is not Demo, so the game goes on.
    [Theory]
    [InlineData(72)]
    [InlineData(80)]
    public void UpAndDownEndTheMenuAsAnExtendedKeyThatIsNotDemo(int scanCode)
    {
        var (menu, canvas) = Open();

        var answer = menu.PressKey(canvas, (char)scanCode, true);

        Assert.Equal((byte)scanCode, answer);
        Assert.False(PlayDemoMenu.ChoseDemo(answer!.Value, menu.Menu.ExtendedKey));
    }

    [Fact]
    public void EscapeGoesOnToTheGameRatherThanDemo()
    {
        var (menu, canvas) = Open();

        var answer = menu.PressKey(canvas, '\u001b', false);

        Assert.True(menu.Menu.ExtendedKey);
        Assert.False(PlayDemoMenu.ChoseDemo(answer!.Value, menu.Menu.ExtendedKey));
    }

    [Fact]
    public void LeftAndRightMoveTheHighlightWithWrap()
    {
        var (menu, canvas) = Open();

        Assert.Null(menu.PressKey(canvas, (char)77, true));
        Assert.Equal(2, menu.Menu.SelectedChoice);
        Assert.Null(menu.PressKey(canvas, (char)77, true));
        Assert.Equal(1, menu.Menu.SelectedChoice);
        Assert.Null(menu.PressKey(canvas, (char)75, true));
        Assert.Equal(2, menu.Menu.SelectedChoice);
    }

    // fixmain.pas:101: autoTimeout 3000 hundredths of a second, answer 'D'.
    [Fact]
    public void ThirtySecondsWithNoKeyAnswerDemo()
    {
        var (menu, _) = Open();

        Assert.Null(menu.Advance(29_999));
        var answer = menu.Advance(1);

        Assert.Equal(PlayDemoMenu.DemoAnswer, answer);
        Assert.True(PlayDemoMenu.ChoseDemo(answer!.Value, menu.Menu.ExtendedKey));
    }

    // fixmain.pas:144: the menu after the demo waits ten seconds, and opens on Demo.
    [Fact]
    public void TheMenuAfterTheDemoWaitsTenSecondsAndOpensOnDemo()
    {
        var (menu, _) = Open(afterDemo: true);

        Assert.Equal(2, menu.Menu.SelectedChoice);
        Assert.Null(menu.Advance(9_999));
        Assert.Equal(PlayDemoMenu.DemoAnswer, menu.Advance(1));
    }

    // menucore.pas:571-621: a click on a word answers with it.
    [Theory]
    [InlineData(PlayDemoQueryLength + 1, 0)]
    [InlineData(PlayDemoQueryLength + 6, 1)]
    public void AClickOnAWordAnswersWithIt(int column, int expected)
    {
        var (menu, canvas) = Open();

        var click = menu.PressClick(canvas, column, 24, new MenuClickContext());

        Assert.NotNull(click);
        Assert.Equal(expected, (int)click!.Value);
    }

    private const int PlayDemoQueryLength = 23;
}
