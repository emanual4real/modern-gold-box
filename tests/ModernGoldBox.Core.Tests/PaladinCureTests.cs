using ModernGoldBox.Core.Characters;

namespace ModernGoldBox.Core.Tests;

public sealed class PaladinCureTests
{
    // DKK effhndlr.pas:1751, a level's cures; viewchar.pas:1190-1196, an okay paladin out of combat.
    [Theory]
    [InlineData(1, 0, true)]
    [InlineData(4, 1, false)]
    [InlineData(5, 1, true)]
    [InlineData(5, 2, false)]
    [InlineData(10, 2, true)]
    public void APaladinHasOneCureAndOneForEachFiveLevels(int level, int used, bool can) =>
        Assert.Equal(can, PaladinRules.CanCureDisease(true, level, CreatureStatus.Okay, false, used));

    [Fact]
    public void OnlyAnOkayPaladinOutOfCombatCures()
    {
        Assert.False(PaladinRules.CanCureDisease(false, 5, CreatureStatus.Okay, false, 0));
        Assert.False(PaladinRules.CanCureDisease(true, 5, CreatureStatus.Okay, true, 0));
        Assert.False(PaladinRules.CanCureDisease(true, 5, CreatureStatus.Unconscious, false, 0));
    }
}
