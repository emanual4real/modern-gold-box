using DeathKnightsOfKrynn.Core.Input;
using DeathKnightsOfKrynn.Presentation;
using ModernGoldBox.Presentation;

namespace DeathKnightsOfKrynn.Presentation.Tests;

public sealed class CampMenuTests
{
    private static CanvasText Text() => new(Enumerable.Repeat((byte)0xFF, CanvasText.GlyphCount * 8).ToArray());

    private static (CampMenu Menu, IndexedCanvas Canvas) Open()
    {
        var text = Text();
        var menu = new CampMenu(text, new HorizontalMenuView(text, new HorizontalMenu()));
        var canvas = new IndexedCanvas(320, 200);
        menu.Begin(canvas);
        return (menu, canvas);
    }

    // camp.pas:1306-1321: the heading is written in light green at (1,18).
    [Fact]
    public void BeginWritesTheHeading()
    {
        var (menu, canvas) = Open();
        Assert.True(menu.IsOpen);
        Assert.Equal(10, canvas[1 * 8, 18 * 8]);
    }

    // camp.pas:1327-1347: the first word is Save; Enter chooses it.
    [Fact]
    public void EnterChoosesSave()
    {
        var (menu, canvas) = Open();
        Assert.Equal(CampChoice.Save, menu.PressKey(canvas, '\r', false)?.Choice);
    }

    [Fact]
    public void EscapeIsExit()
    {
        var (menu, canvas) = Open();
        Assert.Equal(CampChoice.Exit, menu.PressKey(canvas, (char)27, true)?.Choice);
    }

    // camp.pas:1342: after a save, the quit question defaults to no.
    [Fact]
    public void TheQuitQuestionDefaultsToNo()
    {
        var (menu, canvas) = Open();
        menu.AskQuit(canvas);
        Assert.Equal(CampChoice.QuitNo, menu.PressKey(canvas, '\r', false)?.Choice);
    }
}
