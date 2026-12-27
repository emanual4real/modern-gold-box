using Krynn.Core.Magic;
using Krynn.Core.Moons;

namespace Krynn.Core.Tests;

public sealed class CasterLevelRulesTests
{
    private sealed class Subject(int cleric = 0, int ranger = 0, int mage = 0, int knight = 0, int paladin = 0, byte robe = 0)
        : ICasterLevelSubject
    {
        public byte RobeOrder => robe;

        public int ClassLevel(int classId) => classId switch { 0 => cleric, 3 => paladin, 4 => ranger, 5 => mage, 7 => knight, _ => 0 };
    }

    private static IRobeMoonSource Moon(byte phase) => new FuncRobeMoonSource(_ => phase);

    [Fact]
    public void WithoutACastingClassTheLevelIsSix() =>
        Assert.Equal(6, CasterLevelRules.Calculate(new Subject(knight: 8, ranger: 7), 0, null));

    [Theory]
    [InlineData(0, 5, 9, 9)]
    [InlineData(2, 10, 9, 10)]
    public void ClericSpellsUseTheHigherOfClericAndKnightWithoutAnOffset(byte castClass, int cleric, int knight, int expected) =>
        Assert.Equal(expected, CasterLevelRules.Calculate(new Subject(cleric: cleric, knight: knight), castClass, null));

    [Theory]
    [InlineData(8, 6)]
    [InlineData(9, 9)]
    [InlineData(11, 11)]
    public void APaladinCastsAtItsLevelFromLevelNine(int paladin, int expected) =>
        // CH-D4 (user, 2026-12-24): DKK's source gives 6 whatever the level (charhlp.pas:1472-1480).
        Assert.Equal(expected, CasterLevelRules.Calculate(new Subject(paladin: paladin), 0, null));

    [Theory]
    [InlineData(7, 0)]
    [InlineData(8, 1)]
    [InlineData(12, 5)]
    public void RangerSpellsAreSevenBelowTheRangerLevel(int ranger, int expected) =>
        Assert.Equal(expected, CasterLevelRules.Calculate(new Subject(ranger: ranger, mage: 1), 1, null));

    [Fact]
    public void MageSpellsUseTheRangerLevelWithoutAnOffset() =>
        Assert.Equal(9, CasterLevelRules.Calculate(new Subject(ranger: 9, mage: 4), 3, null));

    [Theory]
    [InlineData(0, 5)]
    [InlineData(1, 6)]
    [InlineData(2, 7)]
    public void ARobedMagesLevelFollowsItsMoon(byte phase, int expected) =>
        Assert.Equal(expected, CasterLevelRules.Calculate(new Subject(mage: 6, robe: 1), 3, Moon(phase)));

    [Fact]
    public void ClassFourIsTwelveAndAnItemSpellIsSixExceptThat()
    {
        Assert.Equal(12, CasterLevelRules.Calculate(new Subject(cleric: 1), 4, null));
        Assert.Equal(6, CasterLevelRules.ForItem(9, 0, usedItem: true));
        Assert.Equal(12, CasterLevelRules.ForItem(12, 4, usedItem: true));
        Assert.Equal(9, CasterLevelRules.ForItem(9, 0, usedItem: false));
    }
}
