using DeathKnightsOfKrynn.Core.Input;
using DeathKnightsOfKrynn.Presentation;
using ModernGoldBox.Presentation;

namespace DeathKnightsOfKrynn.Presentation.Tests;

public sealed class HorizontalMenuViewTests
{
    private static CanvasText Text() => new(Enumerable.Repeat((byte)0xFF, CanvasText.GlyphCount * 8).ToArray());

    private static int At(IndexedCanvas canvas, int column, int row) => canvas[column * 8, row * 8];

    // menucore.pas:DisplayOption (186-215): the current word in black on the highlight color, the other words' hotkeys in the
    // highlight color and their other letters in the item color. A solid glyph shows the foreground color.
    [Fact]
    public void TheCurrentWordIsReversedAndTheHotkeysShowInWhite()
    {
        var canvas = new IndexedCanvas(320, 200);
        var view = new HorizontalMenuView(Text(), new HorizontalMenu());

        view.Menu.EnableChoices(1);
        view.Open(canvas, "", "Move Area");

        Assert.Equal(0, At(canvas, 0, 24));
        Assert.Equal(0, At(canvas, 3, 24));
        Assert.Equal(15, At(canvas, 5, 24));
        Assert.Equal(10, At(canvas, 6, 24));
    }

    // menucore.pas:134-190: the label is drawn in the label color on row 24 and the words follow it.
    [Fact]
    public void TheLabelComesFirst()
    {
        var canvas = new IndexedCanvas(320, 200);
        var view = new HorizontalMenuView(Text(), new HorizontalMenu());

        view.Menu.EnableChoices(0);
        view.Open(canvas, "Go? ", "Yes");

        Assert.Equal(13, At(canvas, 0, 24));
        Assert.Equal(0, At(canvas, 4, 24));
    }

    // menucore.pas:384-425: a hotkey answers with the ordinal of its word.
    [Fact]
    public void AHotkeyAnswersWithTheWordsOrdinal()
    {
        var canvas = new IndexedCanvas(320, 200);
        var view = new HorizontalMenuView(Text(), new HorizontalMenu());
        view.Menu.EnableChoices(1);
        view.Open(canvas, "", "Move Area");

        Assert.Equal((byte?)1, view.PressKey(canvas, 'a', false));
        Assert.False(view.IsOpen);
    }

    // menucore.pas:995-1005: YesNoMenu starts on the default and asks again when Escape answers.
    [Fact]
    public void YesNoStartsOnTheDefaultAndAsksAgainOnEscape()
    {
        var canvas = new IndexedCanvas(320, 200);
        var view = new HorizontalMenuView(Text(), new HorizontalMenu());

        view.OpenYesNo(canvas, "Sure? ", 1);

        Assert.Equal(2, view.Menu.SelectedChoice);
        Assert.Null(view.PressKey(canvas, (char)27, false));
        Assert.True(view.IsOpen);
        Assert.Equal((byte?)0, view.PressKey(canvas, 'Y', false));
    }

    // explore.pas:99-147: Move switches to the arrow keys' menu; the arrows walk and turn; Escape goes back.
    [Fact]
    public void TheMoveWordSwitchesToTheArrowKeysAndEscapeReturns()
    {
        var canvas = new IndexedCanvas(320, 200);
        var text = Text();
        var menus = new ExplorationMenus(new HorizontalMenuView(text, new HorizontalMenu()));
        menus.Open(canvas);

        Assert.Null(menus.PressKey(canvas, 'M', false, text));
        Assert.True(menus.ExtendedMode);
        Assert.Equal(ExplorationCommand.MoveForward, menus.PressKey(canvas, (char)72, true, text));
        Assert.Equal(ExplorationCommand.TurnLeft, menus.PressKey(canvas, (char)75, true, text));
        Assert.Equal(ExplorationCommand.TurnRight, menus.PressKey(canvas, (char)77, true, text));
        Assert.Equal(ExplorationCommand.TurnAround, menus.PressKey(canvas, (char)80, true, text));
        Assert.Null(menus.PressKey(canvas, (char)27, false, text));
        Assert.False(menus.ExtendedMode);
    }
}
