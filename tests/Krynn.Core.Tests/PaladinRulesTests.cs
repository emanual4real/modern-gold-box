using Krynn.Core.Characters;
using ModernGoldBox.Core.Characters;

namespace Krynn.Core.Tests;

// Expectations come from viewchar.pas (DKK): CanHeal 1179-1185 and PaladinLayOnHands 1200-1218.
public sealed class PaladinRulesTests
{
    [Theory]
    [InlineData(CharacterClass.Paladin, CreatureStatus.Okay, false, false, true)]
    [InlineData(CharacterClass.Fighter, CreatureStatus.Okay, false, false, false)]
    [InlineData(CharacterClass.Paladin, CreatureStatus.Unconscious, false, false, false)]
    [InlineData(CharacterClass.Paladin, CreatureStatus.Okay, true, false, false)]
    [InlineData(CharacterClass.Paladin, CreatureStatus.Okay, false, true, false)]
    public void OnlyAnOkayPaladinOutOfCombatOnceADayLaysOnHands(
        CharacterClass characterClass, CreatureStatus status, bool inCombat, bool used, bool expected) =>
        Assert.Equal(expected, PaladinRules.CanLayOnHands(characterClass, status, inCombat, used));

    [Fact]
    public void ItHealsTwiceTheLevel() => Assert.Equal(14, PaladinRules.LayOnHandsHitPoints(7));
}
