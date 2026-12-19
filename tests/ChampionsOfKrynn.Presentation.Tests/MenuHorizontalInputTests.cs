using ChampionsOfKrynn.Presentation.MainMenu;

namespace ChampionsOfKrynn.Presentation.Tests;

// menucore.pas:MenuHorizontal, key dispatch (lines 247-422).
public sealed class MenuHorizontalInputTests
{
    private static MenuHorizontalAnswer? Route(
        HorizontalMenuSession menu,
        MenuKey key,
        bool reinterpret = true) =>
        MenuHorizontalInput.Route(menu, key, reinterpret);

    [Fact]
    public void LeftAndRightWrapTheHighlightWithSeveralOptions()
    {
        var menu = new HorizontalMenuSession("Move Encamp");

        Assert.Null(Route(menu, MenuKey.Left));
        Assert.Equal(1, menu.Selection);
        Assert.Null(Route(menu, MenuKey.Right));
        Assert.Equal(0, menu.Selection);
    }

    [Fact]
    public void FourAndSixMoveTheHighlightWithSeveralOptions()
    {
        var menu = new HorizontalMenuSession("Move Encamp");

        Assert.Null(Route(menu, MenuKey.Character('4')));
        Assert.Equal(1, menu.Selection);
        Assert.Null(Route(menu, MenuKey.Character('6')));
        Assert.Equal(0, menu.Selection);
    }

    [Fact]
    public void WithOneOptionEveryExtendedKeyEndsTheMenu()
    {
        var menu = new HorizontalMenuSession("Exit");

        Assert.Equal(
            new MenuHorizontalAnswer((char)MenuScanCode.Left, true),
            Route(menu, MenuKey.Left));
        Assert.Equal(
            new MenuHorizontalAnswer((char)MenuScanCode.Right, true),
            Route(menu, MenuKey.Right));
    }

    [Fact]
    public void WithOneOptionFourAndSixAreReinterpretedAsArrows()
    {
        var menu = new HorizontalMenuSession("Exit");

        Assert.Equal(
            new MenuHorizontalAnswer((char)MenuScanCode.Left, true),
            Route(menu, MenuKey.Character('4')));
        Assert.Equal(
            new MenuHorizontalAnswer((char)MenuScanCode.Right, true),
            Route(menu, MenuKey.Character('6')));
        Assert.Equal(
            new MenuHorizontalAnswer('4', false),
            Route(menu, MenuKey.Character('4'), reinterpret: false));
    }

    [Theory]
    [InlineData('1', MenuScanCode.End)]
    [InlineData('2', MenuScanCode.Down)]
    [InlineData('3', MenuScanCode.PageDown)]
    [InlineData('5', 32)]
    [InlineData('7', MenuScanCode.Home)]
    [InlineData('8', MenuScanCode.Up)]
    [InlineData('9', MenuScanCode.PageUp)]
    [InlineData('\\', (byte)'7')]
    public void ReinterpretTurnsDigitsIntoScanCodes(char key, byte scanCode)
    {
        var menu = new HorizontalMenuSession("Move Area Cast");

        Assert.Equal(
            new MenuHorizontalAnswer((char)scanCode, true),
            Route(menu, MenuKey.Character(key)));
    }

    [Fact]
    public void DigitsWithoutReinterpretAreIgnoredUnlessOnTheMenu()
    {
        var menu = new HorizontalMenuSession("Move Area");

        Assert.Null(Route(menu, MenuKey.Character('8'), reinterpret: false));
        Assert.Null(Route(menu, MenuKey.Character('0')));
    }

    [Fact]
    public void ALetterOnTheMenuSelectsAndEndsIgnoringCase()
    {
        var menu = new HorizontalMenuSession("Move Area Cast");

        Assert.Equal(
            new MenuHorizontalAnswer('C', false),
            Route(menu, MenuKey.Character('c')));
        Assert.Equal(2, menu.Selection);
    }

    [Fact]
    public void ALetterOffTheMenuIsIgnored()
    {
        var menu = new HorizontalMenuSession("Move Area");

        Assert.Null(Route(menu, MenuKey.Character('z')));
        Assert.Null(Route(menu, MenuKey.Character('?')));
        Assert.Equal(0, menu.Selection);
    }

    [Fact]
    public void EnterAnswersTheHighlightedOption()
    {
        var menu = new HorizontalMenuSession("Move Area Cast");
        menu.Select(1);

        Assert.Equal(
            new MenuHorizontalAnswer('A', false),
            Route(menu, MenuKey.Enter));
    }

    [Fact]
    public void EscapeAnswersNoneAndSpaceAnswersSpace()
    {
        var menu = new HorizontalMenuSession("Move Area");

        Assert.Equal(
            new MenuHorizontalAnswer('\0', false),
            Route(menu, MenuKey.Escape));
        Assert.Equal(
            new MenuHorizontalAnswer(' ', false),
            Route(menu, MenuKey.Space));
    }

    [Fact]
    public void OtherExtendedKeysEndTheMenuAsExtended()
    {
        var menu = new HorizontalMenuSession("Move Area");

        Assert.Equal(
            new MenuHorizontalAnswer((char)MenuScanCode.Up, true),
            Route(menu, MenuKey.Up));
        Assert.Equal(0, menu.Selection);
    }

    [Fact]
    public void SharedChoiceFallsBackToTheFirstOptionPastTheMenu()
    {
        var shared = new SharedHorizontalChoice { Value = 6 };

        Assert.Equal(6, shared.ClampTo(7));
        Assert.Equal(0, shared.ClampTo(1));
        Assert.Equal(0, shared.Value);
    }
}
