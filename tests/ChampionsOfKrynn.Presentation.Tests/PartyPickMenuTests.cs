using ChampionsOfKrynn.Presentation.MainMenu;
using ModernGoldBox.Presentation;

namespace ChampionsOfKrynn.Presentation.Tests;

// viewchar.pas:PickCharacter (CoK 1193-1210; DKK 1237-1260) on the shared horizontal menu.
public sealed class PartyPickMenuTests
{
    private static (PartyPickMenu Menu, IndexedCanvas Canvas) Open(int count = 4, int current = 1)
    {
        var canvas = new IndexedCanvas(320, 200);
        var menu = new PartyPickMenu(new CanvasText(new byte[CanvasText.GlyphCount * 8]));
        menu.Open(canvas, count, current);
        return (menu, canvas);
    }

    [Theory]
    [InlineData('S', PartyPickKind.Select)]
    [InlineData('\r', PartyPickKind.Select)]
    [InlineData('E', PartyPickKind.Exit)]
    [InlineData('\u001b', PartyPickKind.Exit)]
    public void ASelectOrExitKeyEndsTheMenu(char key, PartyPickKind expected)
    {
        var (menu, canvas) = Open();

        var answer = menu.PressKey(canvas, key, false, 1);

        Assert.Equal(expected, answer.Kind);
        Assert.False(menu.IsOpen);
    }

    [Theory]
    [InlineData(72, PartyPickKind.Previous)]
    [InlineData(80, PartyPickKind.Next)]
    public void UpAndDownMoveTheHighlightAndTheMenuOpensAgain(int scanCode, PartyPickKind expected)
    {
        var (menu, canvas) = Open();

        var answer = menu.PressKey(canvas, (char)scanCode, true, 1);

        Assert.Equal(expected, answer.Kind);
        Assert.True(menu.IsOpen);
    }

    // DKK viewchar.pas:1123-1138: an extended key other than Up and Down changes nothing.
    [Theory]
    [InlineData(73)]
    [InlineData(71)]
    public void OtherExtendedKeysChangeNothing(int scanCode)
    {
        var (menu, canvas) = Open();

        var answer = menu.PressKey(canvas, (char)scanCode, true, 1);

        Assert.Equal(PartyPickKind.None, answer.Kind);
        Assert.True(menu.IsOpen);
    }

    [Fact]
    public void LeftAndRightMoveBetweenSelectAndExitWithoutAnswering()
    {
        var (menu, canvas) = Open();

        Assert.Equal(PartyPickKind.None, menu.PressKey(canvas, (char)77, true, 1).Kind);
        Assert.Equal(PartyPickKind.Exit, menu.PressKey(canvas, '\r', false, 1).Kind);
    }

    // menucore.pas:242-266: a click on another member of the roster moves the highlight to it; a click on the highlighted one takes it.
    [Fact]
    public void AClickOnAnotherMemberMovesToIt()
    {
        var (menu, canvas) = Open(4, 1);

        var answer = menu.PressClick(canvas, 10, PartyPickMenu.PanelTop + 3, 1);

        Assert.Equal(PartyPickKind.MoveTo, answer.Kind);
        Assert.Equal(3, answer.Index);
        Assert.True(menu.IsOpen);
    }

    [Fact]
    public void AClickOnTheHighlightedMemberSelectsIt()
    {
        var (menu, canvas) = Open(4, 1);

        var answer = menu.PressClick(canvas, 10, PartyPickMenu.PanelTop + 1, 1);

        Assert.Equal(PartyPickKind.Select, answer.Kind);
    }

    [Fact]
    public void AClickOnAWordOfTheBottomLineAnswersWithIt()
    {
        var (menu, canvas) = Open();
        var exitColumn = PartyPickMenu.Query.Length + "Select ".Length + 1;

        var answer = menu.PressClick(canvas, exitColumn, 24, 1);

        Assert.Equal(PartyPickKind.Exit, answer.Kind);
    }
}
