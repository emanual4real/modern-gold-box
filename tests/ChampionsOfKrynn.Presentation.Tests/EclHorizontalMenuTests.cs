using ChampionsOfKrynn.Presentation.Exploration;

namespace ChampionsOfKrynn.Presentation.Tests;

public sealed class EclHorizontalMenuTests
{
    [Fact]
    public void ShowsEachOptionLowercasedWithItsHotkeyCapitalized()
    {
        // eclvm.pas:EclHMenu, lines 680-682, and eclmenu.pas:MenuToOptions,
        // lines 927-934.
        var menu = EclHorizontalMenu.Create(["ALPHA", "BRAVO TWO", "CAB"]);

        Assert.Equal("Alpha Bravo two Cab", menu.Text);
        Assert.Equal("ABC", menu.Hotkeys);
        Assert.Equal([(0, 4), (6, 14), (16, 18)], menu.Options);
    }

    [Fact]
    public void SeveralOptionsAreLightGreenWithWhiteHotkeysAndAnInverseHighlight()
    {
        // eclvm.pas:EclHMenu, lines 675-678; menucore.pas:DisplayOption,
        // lines 188-195.
        var menu = EclHorizontalMenu.Create(["ALPHA", "BRAVO"]);

        Assert.Equal((byte)10, menu.MenuColor);
        Assert.False(menu.AcceptsEnter);
        for (var column = 0; column <= 4; column++)
        {
            Assert.Equal(((byte)0, (byte)15), menu.ColorAt(column, 0));
        }
        Assert.Equal(((byte)10, (byte)0), menu.ColorAt(5, 0));
        Assert.Equal(((byte)15, (byte)0), menu.ColorAt(6, 0));
        for (var column = 7; column <= 10; column++)
        {
            Assert.Equal(((byte)10, (byte)0), menu.ColorAt(column, 0));
        }
        Assert.Equal(((byte)15, (byte)0), menu.ColorAt(0, 1));
        Assert.Equal(((byte)0, (byte)15), menu.ColorAt(6, 1));
    }

    [Fact]
    public void ASingleOptionIsWhiteAndAcceptsEnter()
    {
        // eclvm.pas:EclHMenu, lines 669-674.
        var menu = EclHorizontalMenu.Create(["GO ON"]);

        Assert.Equal("Go on", menu.Text);
        Assert.Equal((byte)15, menu.MenuColor);
        Assert.True(menu.AcceptsEnter);
        Assert.Equal(0, menu.AnswerForSelection(0));
        Assert.Equal(((byte)0, (byte)15), menu.ColorAt(4, 0));
        Assert.Equal(((byte)15, (byte)0), menu.ColorAt(4, -1));
    }

    [Fact]
    public void HotkeysAnswerTheirPlaceAndOtherKeysNameNoOption()
    {
        // menucore.pas:MenuHorizontal, lines 398-409; eclmenu.pas, lines
        // 958-965.
        var menu = EclHorizontalMenu.Create(["ALPHA", "BRAVO", "CAB"]);

        Assert.Equal(1, menu.FindOption('b'));
        Assert.Equal(1, menu.AnswerFor('b'));
        Assert.Equal(2, menu.AnswerForSelection(2));
        Assert.Null(menu.FindOption('L'));
        Assert.Null(menu.FindOption(' '));
    }

    [Fact]
    public void ARepeatedHotkeyHighlightsTheLastButAnswersTheFirst()
    {
        // SOURCE DEFECT: MenuHorizontal keeps scanning after a match
        // (lines 401-409), so the highlight lands on the last option with
        // the letter, while MenuHorizontalCharacterSelect answers the
        // first (lines 959-961). Enter on the later option returns the
        // same letter (line 361), so it can never be answered.
        var menu = EclHorizontalMenu.Create(["WEST", "ALE", "WALK"]);

        Assert.Equal("WAW", menu.Hotkeys);
        Assert.Equal(2, menu.FindOption('W'));
        Assert.Equal(0, menu.AnswerFor('W'));
        Assert.Equal(0, menu.AnswerForSelection(2));
    }

    [Fact]
    public void DigitsAreLoweredIntoCapitalsThatSplitOptions()
    {
        // SOURCE DEFECT: MenuToOptions adds 32 to digits too (line 929),
        // making '1' a 'Q' that ParseMenu treats as another option; it is
        // no hotkey, so choosing it answers 255.
        var menu = EclHorizontalMenu.Create(["ROOM 1"]);

        Assert.Equal("Room Q", menu.Text);
        Assert.Equal("R", menu.Hotkeys);
        Assert.Equal([(0, 3), (5, 5)], menu.Options);
        Assert.Equal(1, menu.FindOption('Q'));
        Assert.Equal(EclHorizontalMenu.NoOption, menu.AnswerFor('Q'));
    }

    [Fact]
    public void TheMenuIsBuiltInFiftyCharactersAndShownInForty()
    {
        // eclvm.pas:EclHMenu, line 656 (String[50]); MenuHorizontal takes
        // a TStr40.
        var menu = EclHorizontalMenu.Create(
            ["AAAAAAAAAAAAAAAAAAAA", "BBBBBBBBBBBBBBBBBBBB", "CCCCCCCCCCC"]);

        Assert.Equal(40, menu.Text.Length);
        Assert.Equal("ABC", menu.Hotkeys);
        Assert.Equal(2, menu.Options.Count);
    }
}
