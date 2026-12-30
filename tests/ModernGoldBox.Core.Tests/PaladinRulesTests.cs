using ModernGoldBox.Core.Characters;

namespace ModernGoldBox.Core.Tests;

// Expectations come from viewchar.pas (DKK): CanHeal 1179-1185 and PaladinLayOnHands 1200-1218.
public sealed class PaladinRulesTests
{
    [Theory]
    [InlineData(true, CreatureStatus.Okay, false, false, true)]
    [InlineData(false, CreatureStatus.Okay, false, false, false)]
    [InlineData(true, CreatureStatus.Unconscious, false, false, false)]
    [InlineData(true, CreatureStatus.Okay, true, false, false)]
    [InlineData(true, CreatureStatus.Okay, false, true, false)]
    public void OnlyAnOkayPaladinOutOfCombatOnceADayLaysOnHands(
        bool paladin, CreatureStatus status, bool inCombat, bool used, bool expected) =>
        Assert.Equal(expected, PaladinRules.CanLayOnHands(paladin, status, inCombat, used));

    [Fact]
    public void ItHealsTwiceTheLevel() => Assert.Equal(14, PaladinRules.LayOnHandsHitPoints(7));
}
