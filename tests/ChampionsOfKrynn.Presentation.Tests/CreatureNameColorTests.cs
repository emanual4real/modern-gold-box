using ChampionsOfKrynn.Presentation.Characters;

namespace ChampionsOfKrynn.Presentation.Tests;

public sealed class CreatureNameColorTests
{
    // DKK charhlp.pas:1039-1053 order of precedence.
    [Theory]
    [InlineData(false, true, true, 12)]
    [InlineData(true, true, true, 14)]
    [InlineData(true, false, true, 13)]
    [InlineData(true, false, false, 11)]
    public void FollowsDisplayCreatureName(
        bool inPlay,
        bool enemyInCombat,
        bool readyToTrain,
        byte expected) =>
        Assert.Equal(
            expected,
            CreatureNameColor.For(inPlay, enemyInCombat, readyToTrain));
}
