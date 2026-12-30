using Krynn.Core.Characters;
using Krynn.Core.Combat;
using ModernGoldBox.Core.Characters;

namespace Krynn.Core.Tests;

public sealed class AfterCombatRulesTests
{
    [Fact]
    public void TreasureAndClassesSetTheExperience()
    {
        // postcbt.pas:DetermineLootExp and AwardExperience.
        Assert.Equal(2 + 250 + 2200 + 800, AfterCombatRules.TreasureExperience(1, 1, 1, [2, 0, -1]));
        Assert.Equal(110, AfterCombatRules.MemberExperience(CharacterClass.Cleric, _ => 15, 100));
        Assert.Equal(100, AfterCombatRules.MemberExperience(CharacterClass.Fighter, _ => 15, 100));
        Assert.Equal(50, AfterCombatRules.MemberExperience(CharacterClass.FighterMage, _ => 18, 100));
        Assert.Equal(33, AfterCombatRules.MemberExperience(CharacterClass.ClericFighterMage, _ => 18, 100));
    }
}
