using Krynn.Presentation;
using ModernGoldBox.Presentation;
using ModernGoldBox.Presentation.Menus;

namespace DeathKnightsOfKrynn.Presentation.Tests;

// eclmenu.pas:MenuHorizontalCharacterSelect (DKK 762-785, CoK 938-966), with the user decisions of 2026-12-27.
public sealed class ScriptMenuSelectTests
{
    private readonly IndexedCanvas canvas = new(320, 200);

    private ScriptMenuSelect Open(string menu, bool enterOk = false, bool byHotkey = false)
    {
        var text = new CanvasText(new byte[CanvasText.GlyphCount * CanvasText.CellSize]);
        var select = new ScriptMenuSelect(new HorizontalMenuView(text, new HorizontalMenu()));
        select.Open(canvas, string.Empty, menu, enterOk, answerByHotkey: byHotkey);
        return select;
    }

    [Fact]
    public void AHotkeyOrEnterChoosesAWord()
    {
        Assert.Equal(1, Open("~NORTH ~SOUTH").PressKey(canvas, 's', false).Choice);
        var select = Open("~NORTH ~SOUTH");
        select.PressKey(canvas, (char)77, true);
        Assert.Equal(1, select.PressKey(canvas, '\r', false).Choice);
    }

    [Theory]
    [InlineData(false, null)]
    [InlineData(true, 0)]
    public void EscapeAnswersOnlyWhereItIsAllowed(bool enterOk, int? choice) =>
        Assert.Equal(choice, Open("~GO", enterOk).PressKey(canvas, (char)27, false).Choice);

    [Theory]
    [InlineData(72, 72)]
    [InlineData(80, 80)]
    [InlineData(71, 0)]
    [InlineData(75, 0)]
    public void OnlyUpAndDownChangeTheMember(int key, int member) =>
        Assert.Equal(new ScriptMenuAnswer(null, (byte)member), Open("~GO").PressKey(canvas, (char)key, true));

    [Fact]
    public void AClickOnAWordChoosesItAndBlankScreenDoesNothing()
    {
        var select = Open("~NORTH ~SOUTH");

        Assert.Null(select.PressClick(canvas, 20, 10, new MenuClickContext()).Choice);
        Assert.Equal(1, select.PressClick(canvas, 6, 24, new MenuClickContext()).Choice);
    }

    // A digit after '~' becomes a capital that starts another word: CoK answers by hotkey, so later words keep their numbers.
    [Fact]
    public void AnsweringByHotkeyKeepsTheNumbersWhenADigitSplitsAWord()
    {
        Assert.Equal(1, Open("~ROOM 1 ~NEXT", byHotkey: true).PressKey(canvas, 'N', false).Choice);
        Assert.Equal(255, Open("~ROOM 1 ~NEXT", byHotkey: true).PressKey(canvas, 'Q', false).Choice);
    }
}
