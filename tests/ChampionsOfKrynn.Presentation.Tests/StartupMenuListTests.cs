using ChampionsOfKrynn.Presentation.MainMenu;
using ModernGoldBox.Presentation;

namespace ChampionsOfKrynn.Presentation.Tests;

// chargen.pas:177-181 and 1188-1189 on the shared vertical menu (docs/krynn/dkk/compare/menucore.md).
public sealed class StartupMenuListTests
{
    private static readonly string[] Labels = ["Create New Character", "Add Character to Party", "Load Saved Game", "Exit to DOS"];

    private static CanvasText Blank() => new(new byte[CanvasText.GlyphCount * 8]);

    private static (StartupMenuList List, IndexedCanvas Canvas) Open(int index = 0)
    {
        var canvas = new IndexedCanvas(320, 200);
        var list = new StartupMenuList(Blank());
        list.Open(canvas, StartupMenuList.MainMenu, Labels, 0, index);
        return (list, canvas);
    }

    // A blank font shows a highlighted row as its background color (15) and the others as black.
    private static bool IsHighlighted(IndexedCanvas canvas, int row) => canvas[StartupMenuList.MainMenu.Left * 8, row * 8] == 15;

    [Fact]
    public void TheCursorStartsOnTheRowTheCallerKept()
    {
        var (_, canvas) = Open(2);

        Assert.False(IsHighlighted(canvas, 12));
        Assert.True(IsHighlighted(canvas, 14));
    }

    [Fact]
    public void DownAndUpMoveTheCursorAndWrap()
    {
        var (list, canvas) = Open();

        Assert.Null(list.PressKey(canvas, (char)80, true));
        Assert.True(IsHighlighted(canvas, 13));
        Assert.Null(list.PressKey(canvas, (char)72, true));
        Assert.Null(list.PressKey(canvas, (char)72, true));
        Assert.True(IsHighlighted(canvas, 15));
    }

    [Fact]
    public void EnterChoosesTheRowUnderTheCursor()
    {
        var (list, canvas) = Open(1);

        var result = list.PressKey(canvas, '\r', false);

        Assert.Equal(1, result!.Row);
        Assert.False(list.IsOpen);
    }

    [Fact]
    public void EscapeChoosesNoRow()
    {
        var (list, canvas) = Open();

        var result = list.PressKey(canvas, '\u001b', false);

        Assert.NotNull(result);
        Assert.Null(result!.Row);
    }

    // MC-1: Space does nothing.
    [Fact]
    public void SpaceDoesNothing()
    {
        var (list, canvas) = Open();

        Assert.Null(list.PressKey(canvas, ' ', false));
        Assert.True(list.IsOpen);
    }

    // MC-5: the first click on a row only highlights it; a click on the highlighted row chooses it.
    [Fact]
    public void AClickHighlightsAndASecondClickChooses()
    {
        var (list, canvas) = Open();

        Assert.Null(list.PressClick(canvas, 20, 14));
        Assert.True(IsHighlighted(canvas, 14));
        Assert.False(IsHighlighted(canvas, 12));
        var result = list.PressClick(canvas, 20, 14);

        Assert.Equal(2, result!.Row);
    }

    // DKK menucore.pas:597-600 (the click rule MC-4 brings to CoK): a click that no region claims ends a one-word menu as Enter does, so on
    // empty space the highlighted row is chosen. CoK's own menucore.pas:279-361 ignored such a click.
    [Fact]
    public void AClickOnEmptySpaceChoosesTheHighlightedRow()
    {
        var (list, canvas) = Open(1);

        var result = list.PressClick(canvas, 2, 13);

        Assert.Equal(1, result!.Row);
    }

    // chargen.pas:180: the words are only "Select", so no row has a hotkey of its own.
    [Fact]
    public void TheLetterOfARowDoesNothing()
    {
        var (list, canvas) = Open();

        Assert.Null(list.PressKey(canvas, 'E', false));
    }

    private static (StartupMenuList List, IndexedCanvas Canvas) OpenAdd(int count, int top = 0, int index = 0)
    {
        var canvas = new IndexedCanvas(320, 200);
        var list = new StartupMenuList(Blank());
        list.Open(canvas, StartupMenuList.AddCharacter, Enumerable.Range(1, count).Select(n => $"Hero {n}").ToArray(), top, index);
        return (list, canvas);
    }

    // chargen.pas:1188: the Add word picks the character under the cursor, by Enter or by its hotkey A.
    [Theory]
    [InlineData('\r')]
    [InlineData('A')]
    public void AddChoosesTheRowUnderTheCursor(char key)
    {
        var (list, canvas) = OpenAdd(5, index: 3);

        var result = list.PressKey(canvas, key, false);

        Assert.Equal(3, result!.Row);
        Assert.Equal(0, result.Key);
    }

    // chargen.pas:1236: E, or Escape, ends the loop; the Exit word gives no row.
    [Theory]
    [InlineData('E')]
    [InlineData('\u001b')]
    public void ExitAndEscapeChooseNoRow(char key)
    {
        var (list, canvas) = OpenAdd(5);

        var result = list.PressKey(canvas, key, false);

        Assert.NotNull(result);
        Assert.Null(result!.Row);
    }

    // menucore.pas:859-863: a list longer than the window's 21 rows offers Next, and PageDown turns the page.
    [Fact]
    public void ALongListPagesAndKeepsItsPageWhenReopened()
    {
        var (list, canvas) = OpenAdd(30);

        Assert.Null(list.PressKey(canvas, (char)81, true));
        Assert.True(list.Top > 0);
        var top = list.Top;

        var reopened = new StartupMenuList(Blank());
        reopened.Open(canvas, StartupMenuList.AddCharacter, Enumerable.Range(1, 30).Select(n => $"Hero {n}").ToArray(), top, list.Index);
        Assert.Equal(top, reopened.Top);
    }
}
