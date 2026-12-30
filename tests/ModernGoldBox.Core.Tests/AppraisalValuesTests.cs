using ModernGoldBox.Core.Items;

namespace ModernGoldBox.Core.Tests;

// money.pas:AppraiseMenu (CoK 798-883, DKK 495-585) and OVL21.PAS:762, AppraiseGems.
public sealed class AppraisalValuesTests
{
    [Theory]
    [InlineData(9, 10, 15, true)]
    [InlineData(10, 10, 0, false)]
    [InlineData(0, 10, 16, false)]
    public void AStoneIsKeptWithRoomForItsWeightAndUnderSixteenItems(int encumbrance, int capacity, int items, bool may) =>
        Assert.Equal(may, AppraisalValues.MayKeep(encumbrance, capacity, items));

    [Fact]
    public void AKeptStoneIsAnItemOfItsValueWeighingOne()
    {
        var stone = AppraisalValues.Stone(47, 122, 250);

        Assert.Equal((47, 122, 250, 1), (stone.Type, stone.NameIds[2], stone.Value, stone.Weight));
    }
}
