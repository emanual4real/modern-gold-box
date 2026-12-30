using Krynn.Core.Characters;

namespace Krynn.Core.Tests;

// Expectations from DKK viewchar.pas:HitPointCap (1354-1401) and charhlp.pas:ClassConAdj, the rule for both games
// (user, 2026-12-27). Classes: 0 cleric, 2 fighter, 3 paladin, 6 thief, 7 knight.
public sealed class HitPointCapRulesTests
{
    [Theory]
    [InlineData(10, 2, 5, 50)] // (0 + 10) * 5
    [InlineData(16, 0, 2, 30)] // a good god's cleric: (2 + 8) * 3
    [InlineData(16, 7, 2, 36)] // (2 + 10) * 3
    [InlineData(18, 3, 2, 28)] // a paladin takes +4: (4 + 10) * 2
    [InlineData(16, 2, 10, 111)] // past the limit: 2 * 9 + 90 + 1 * 3
    [InlineData(18, 2, 10, 129)] // 4 * 9 + 90 + 1 * 3
    public void TheCapFollowsClassAndConstitution(byte constitution, int classIndex, sbyte level, byte expected)
    {
        var levels = new sbyte[8];
        levels[classIndex] = level;

        Assert.Equal(expected, HitPointCapRules.Cap(levels, constitution, 4));
    }

    [Fact]
    public void TheCapAveragesTheClasses()
    {
        // Fighter 5: 50. Thief 4: (0 + 6) * 4 = 24. (50 + 24) div 2 = 37.
        Assert.Equal(37, HitPointCapRules.Cap([0, 0, 5, 0, 0, 0, 4, 0], 10, 0));
    }

    [Fact]
    public void AClassPastTheLimitAddsToTheOthers()
    {
        // Cleric 2 of a good god: (0 + 8) * 3 = 24. Fighter 10: 90 + 3 = 93. (24 + 93) div 2 = 58.
        Assert.Equal(58, HitPointCapRules.Cap([2, 0, 10, 0, 0, 0, 0, 0], 10, 0));
    }
}
