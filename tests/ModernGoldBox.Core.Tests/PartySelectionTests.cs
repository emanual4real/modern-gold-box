using ModernGoldBox.Core.Camp;
using ModernGoldBox.Core.Characters;

namespace ModernGoldBox.Core.Tests;

public sealed class PartySelectionTests
{
    // viewchar.pas:SelectAdjacentCharacter (DKK 1112-1150).
    [Theory]
    [InlineData(0, 72, 2)]
    [InlineData(2, 72, 1)]
    [InlineData(2, 80, 0)]
    [InlineData(0, 80, 1)]
    [InlineData(1, 71, 1)]
    public void AnArrowChoosesTheNeighbour(int current, byte key, int expected) =>
        Assert.Equal(expected, PartyOrder.Adjacent(3, current, key));

    // What the three games say when a character may not join.
    [Theory]
    [InlineData(PartyAdditionFailure.RangerLimit, PartyAdditionRules.TooManyRangersText)]
    [InlineData(PartyAdditionFailure.PaladinWithEvil, PartyAdditionRules.PaladinWithEvilText)]
    [InlineData(PartyAdditionFailure.PartyLimit, null)]
    [InlineData(PartyAdditionFailure.Duplicate, null)]
    public void ARefusalHasItsWords(PartyAdditionFailure failure, string? expected) =>
        Assert.Equal(expected, PartyAdditionRules.Message(failure, () => "Sturm"));

    [Fact]
    public void TheEvilRefusalNamesThePaladin() => Assert.Equal(
        PartyAdditionRules.NoEvilText("Sturm"), PartyAdditionRules.Message(PartyAdditionFailure.EvilWithPaladin, () => "Sturm"));
}
