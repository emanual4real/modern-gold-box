using ModernGoldBox.Core.Items;

namespace ModernGoldBox.Core.Tests;

// Expectations come from DKK charhlp.pas:461-520 and PoR RES12.PAS:417-471.
public sealed class ItemNameRulesTests
{
    private static readonly ItemNamePlurals Plurals = new(55, 93, [30]);

    private static string Build(byte quantity, byte[] ids, byte mask = 0, byte type = 1, bool show = true) =>
        ItemNameRules.Build("", false, quantity, ids, mask, type, id => "w" + id, Plurals, show);

    [Theory]
    [InlineData(0, "w1 ")]
    [InlineData(2, "2 w1s ")]
    public void AStackMakesItsOnlyWordPlural(byte quantity, string text) => Assert.Equal(text, Build(quantity, [1, 0, 0]));

    [Fact]
    public void WordsAreReadFromTheThirdAndHiddenOnesLeftOut()
    {
        Assert.Equal("w3 w2 w1 ", Build(0, [1, 2, 3]));
        Assert.Equal("w2 w1 ", Build(0, [1, 2, 3], mask: 1));
    }

    [Fact]
    public void TheGamesOwnTypesPluralizeDifferently()
    {
        Assert.Equal("2 w3 w1s ", Build(2, [1, 0, 3]));
        Assert.Equal("2 w3s w1 ", Build(2, [1, 0, 3], type: 55));
        Assert.Equal("2 w3s w1 ", Build(2, [1, 0, 3], type: 30));
    }

    [Fact]
    public void AQuantityLeftOutStillPluralizes() => Assert.Equal("w1s ", Build(2, [1, 0, 0], show: false));

    [Fact]
    public void ACharacterCarries1500AndItsStrengthAllowance()
    {
        Assert.Equal(1500, CarryingRules.Capacity(10));
        Assert.Equal(1150, CarryingRules.Capacity(3));
    }
}
