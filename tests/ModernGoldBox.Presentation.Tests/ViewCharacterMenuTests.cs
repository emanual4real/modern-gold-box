using ModernGoldBox.Presentation;

namespace ModernGoldBox.Presentation.Tests;

// viewchar.pas:ViewCharMenu (CoK 321-386; DKK 315-392): which words the sheet's menu offers, and how it is answered.
public sealed class ViewCharacterMenuTests
{
    private static readonly ViewCharacterOffer Everything = new(true, true, true, true, false, true, true);

    private static (ViewCharacterMenu Menu, IndexedCanvas Canvas) Open(ViewCharacterOffer offer)
    {
        var canvas = new IndexedCanvas(320, 200);
        var menu = new ViewCharacterMenu(new CanvasText(new byte[CanvasText.GlyphCount * 8]));
        menu.Open(canvas, offer);
        return (menu, canvas);
    }

    [Fact]
    public void EveryWordIsOfferedInOrderWhenEverythingApplies()
    {
        Assert.Equal(
            [ViewCharacterWord.Items, ViewCharacterWord.Spells, ViewCharacterWord.Trade, ViewCharacterWord.Drop,
             ViewCharacterWord.Heal, ViewCharacterWord.Cure, ViewCharacterWord.Exit],
            ViewCharacterMenu.WordsFor(Everything));
    }

    [Fact]
    public void ExitIsAlwaysOfferedAndNothingElseWithoutAThing()
    {
        Assert.Equal([ViewCharacterWord.Exit], ViewCharacterMenu.WordsFor(default));
    }

    // viewchar.pas:344-348: Trade needs money and a character who may trade.
    [Theory]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    public void TradeNeedsMoneyAndAMayTradeCharacter(bool money, bool mayTrade, bool offered)
    {
        var words = ViewCharacterMenu.WordsFor(new ViewCharacterOffer(false, false, money, mayTrade, false, false, false));

        Assert.Equal(offered, words.Contains(ViewCharacterWord.Trade));
    }

    // DKK viewchar.pas:354-359: Deposit takes Drop's place in a vault.
    [Fact]
    public void DepositReplacesDropInAVault()
    {
        var words = ViewCharacterMenu.WordsFor(new ViewCharacterOffer(false, false, true, false, true, false, false));

        Assert.Contains(ViewCharacterWord.Deposit, words);
        Assert.DoesNotContain(ViewCharacterWord.Drop, words);
    }

    [Theory]
    [InlineData('I', ViewCharacterWord.Items)]
    [InlineData('D', ViewCharacterWord.Drop)]
    [InlineData('E', ViewCharacterWord.Exit)]
    public void AnInitialChoosesItsWord(char key, ViewCharacterWord expected)
    {
        var (menu, canvas) = Open(Everything);

        Assert.Equal(expected, menu.PressKey(canvas, key, false));
    }

    [Fact]
    public void EscapeIsExit()
    {
        var (menu, canvas) = Open(Everything);

        Assert.Equal(ViewCharacterWord.Exit, menu.PressKey(canvas, (char)27, true));
    }

    // DKK viewchar.pas:365-386 (savedChoice): the menu opens on the word last used.
    [Fact]
    public void TheMenuOpensOnTheWordLastUsed()
    {
        var (menu, canvas) = Open(Everything);
        Assert.Equal(ViewCharacterWord.Spells, menu.PressKey(canvas, 'S', false));

        menu.Open(canvas, Everything);

        Assert.Equal(ViewCharacterWord.Spells, menu.PressKey(canvas, '\r', false));
    }

    // DECIDED (user, 2026-12-24): a new View starts on the first word.
    [Fact]
    public void AResetStartsOnTheFirstWord()
    {
        var (menu, canvas) = Open(Everything);
        Assert.Equal(ViewCharacterWord.Spells, menu.PressKey(canvas, 'S', false));

        menu.ResetChoice();
        menu.Open(canvas, Everything);

        Assert.Equal(ViewCharacterWord.Items, menu.PressKey(canvas, '\r', false));
    }
}
