using Krynn.Core.Characters;
using Krynn.Core.Combat;
using Xunit;

namespace Krynn.Core.Tests;

// CoK charhlp.pas:750-765, with the Paladin the user added (CH-D2, 2026-12-23).
public sealed class AttackLevelRulesTests
{
    [Theory]
    [InlineData(CharacterClass.Fighter, 6, 6)]
    [InlineData(CharacterClass.Knight, 5, 5)]
    [InlineData(CharacterClass.Ranger, 4, 4)]
    [InlineData(CharacterClass.Paladin, 7, 7)]
    [InlineData(CharacterClass.Mage, 9, 1)]
    [InlineData(CharacterClass.Cleric, 9, 1)]
    [InlineData(CharacterClass.Fighter, 0, 1)]
    public void OnlyAFightingClassRaisesIt(CharacterClass @class, int level, int expected)
    {
        var levels = new sbyte[8];
        levels[(int)@class] = (sbyte)level;
        Assert.Equal(expected, AttackLevelRules.Calculate(levels, Race.Human));
    }

    [Fact]
    public void TheHighestFightingLevelCounts() =>
        Assert.Equal(5, AttackLevelRules.Calculate([9, 0, 3, 0, 5, 9, 9, 2], Race.Human));

    [Fact]
    public void AMonsterHasOne() =>
        Assert.Equal(1, AttackLevelRules.Calculate([0, 0, 9, 0, 0, 0, 0, 0], Race.Monster));
}
