using ChampionsOfKrynn.Presentation.MainMenu;
using ModernGoldBox.Presentation;

namespace ChampionsOfKrynn.Presentation.Tests;

// chargen.pas:1486-1488 and the icon editor's MenuHorizontal rows, on the shared widgets.
public sealed class AppearanceCanvasMenuTests
{
    private const string Query = "Is this icon ok? ";

    [Theory]
    [InlineData(0, 0)]
    [InlineData(4, 1)]
    public void AClickOnYesOrNoAnswers(int offset, int option)
    {
        var (menu, session, canvas) = Open();
        Confirm(menu, session, canvas);

        Assert.Equal(option, menu.PressClick(canvas, Query.Length + offset, 24));
    }

    [Theory]
    [InlineData('Y', 0)]
    [InlineData('N', 1)]
    public void TheFirstLetterAnswersTheQuestion(char key, int option)
    {
        var (menu, session, canvas) = Open();
        Confirm(menu, session, canvas);

        Assert.Equal(option, menu.PressKey(canvas, key, false));
    }

    // chargen.pas "Parts 1st-color 2nd-color Size Exit".
    [Theory]
    [InlineData('P', 0)]
    [InlineData('1', 1)]
    [InlineData('2', 2)]
    [InlineData('E', 4)]
    public void TheCommandRowTakesItsHotkeys(char key, int option)
    {
        var (menu, _, canvas) = Open();

        Assert.Equal(option, menu.PressKey(canvas, key, false));
    }

    [Fact]
    public void AClickChoosesACommandAndEscapeCancels()
    {
        var (menu, session, canvas) = Open();

        Assert.Equal(0, menu.PressClick(canvas, 0, 24));
        menu.Sync(session, canvas);
        Assert.Equal(AppearanceCanvasMenu.Cancel, menu.PressKey(canvas, (char)27, false));
    }

    private static void Confirm(AppearanceCanvasMenu menu, CharacterAppearanceSession session, IndexedCanvas canvas)
    {
        session.Type('E');
        Assert.Equal(CharacterAppearanceMode.Confirmation, session.Mode);
        menu.Sync(session, canvas);
    }

    private static (AppearanceCanvasMenu, CharacterAppearanceSession, IndexedCanvas) Open()
    {
        var canvas = new IndexedCanvas(320, 200);
        var menu = new AppearanceCanvasMenu(new CanvasText(new byte[CanvasText.GlyphCount * 8]));
        var session = new CharacterAppearanceSession(CharacterAppearanceSessionTests.CreateCharacter());
        menu.Sync(session, canvas);
        return (menu, session, canvas);
    }
}
