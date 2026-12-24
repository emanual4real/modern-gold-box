using ModernGoldBox.Presentation.Menus;
using DeathKnightsOfKrynn.Core.Input;
using DeathKnightsOfKrynn.Presentation;
using ModernGoldBox.Presentation;

namespace DeathKnightsOfKrynn.Presentation.Tests;

// fixmain.pas:60-66: MenuHorizontal(gameTitle, playDemoMenu) with menuTimeout 3000 and menuTimeoutKey 1, then "if menuResult = 1".
public sealed class TitleMenuTests
{
    private static CanvasText Text()
    {
        var font = new byte[CanvasText.GlyphCount * 8];
        for (var glyph = 0; glyph < CanvasText.GlyphCount; glyph++)
        {
            for (var line = 0; line < 8; line++)
            {
                font[(glyph * 8) + line] = (byte)((glyph * 13) + (line * 5) + 1);
            }
        }
        return new CanvasText(font);
    }

    private static (HorizontalMenuView Menu, IndexedCanvas Canvas) Open()
    {
        var canvas = new IndexedCanvas(320, 200);
        return (TitleMenu.Open(canvas, Text()), canvas);
    }

    [Fact]
    public void ItDrawsTheTitleAndTheWordsOnTheBottomLine()
    {
        var (_, canvas) = Open();

        var bottomRow = Enumerable.Range(0, 320).Any(x => Enumerable.Range(24 * 8, 8).Any(y => canvas[x, y] != 0));
        Assert.True(bottomRow);
        Assert.All(canvas.Pixels.Take(24 * 8 * 320), pixel => Assert.Equal(0, pixel));
    }

    [Fact]
    public void EnterChoosesPlayAndGoesOnToTheGame()
    {
        var (menu, canvas) = Open();

        var answer = menu.PressKey(canvas, '\r', false);

        Assert.Equal((byte)0, answer);
        Assert.False(TitleMenu.ChoseDemo(answer!.Value, menu.Menu.ExtendedKey));
    }

    [Theory]
    [InlineData('P', 0)]
    [InlineData('p', 0)]
    [InlineData('D', 1)]
    [InlineData('d', 1)]
    public void AWordsCapitalChoosesIt(char key, int expected)
    {
        var (menu, canvas) = Open();

        Assert.Equal((byte)expected, menu.PressKey(canvas, key, false));
    }

    [Fact]
    public void DemoIsChosenByItsWordNotByEscape()
    {
        var (menu, canvas) = Open();
        var demo = menu.PressKey(canvas, 'D', false);
        Assert.True(TitleMenu.ChoseDemo(demo!.Value, menu.Menu.ExtendedKey));

        var (other, otherCanvas) = Open();
        var escape = other.PressKey(otherCanvas, '\u001b', false);
        Assert.True(other.Menu.ExtendedKey);
        Assert.False(TitleMenu.ChoseDemo(escape!.Value, other.Menu.ExtendedKey));
    }

    [Fact]
    public void ThirtySecondsWithNoKeyAnswerDemo()
    {
        var (menu, _) = Open();

        Assert.Null(menu.Advance(29_999));
        var answer = menu.Advance(1);

        Assert.Equal(TitleMenu.DemoAnswer, answer);
        Assert.True(TitleMenu.ChoseDemo(answer!.Value, menu.Menu.ExtendedKey));
        Assert.False(menu.IsOpen);
    }

    [Fact]
    public void AKeyEndsTheTimeout()
    {
        var (menu, canvas) = Open();
        menu.PressKey(canvas, '\r', false);

        Assert.Null(menu.Advance(60_000));
    }

    // fixmain.pas:94: the menu after the demo waits ten seconds, and the timeout answers Demo again.
    [Fact]
    public void TheMenuAfterTheDemoWaitsTenSeconds()
    {
        var menu = TitleMenu.Open(new IndexedCanvas(320, 200), Text(), TitleMenu.AfterDemoTimeoutMilliseconds);

        Assert.Null(menu.Advance(9_999));
        Assert.Equal(TitleMenu.DemoAnswer, menu.Advance(1));
    }

    // menucore.pas:571-621: a click on the words of the title menu picks the word under the pointer.
    [Theory]
    [InlineData(28, 0)]
    [InlineData(31, 0)]
    [InlineData(33, 1)]
    [InlineData(36, 1)]
    public void AClickOnAWordOfTheTitleMenuAnswersWithIt(int column, int expected)
    {
        var (menu, canvas) = Open();
        var click = menu.PressClick(canvas, column, 24, new MenuClickContext());
        Assert.NotNull(click);
        Assert.Equal(expected, (int)click!.Value);
    }
}
