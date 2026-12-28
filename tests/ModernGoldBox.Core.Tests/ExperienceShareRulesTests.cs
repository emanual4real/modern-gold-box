using ModernGoldBox.Core.Characters;

namespace ModernGoldBox.Core.Tests;

public sealed class ExperienceShareRulesTests
{
    // DKK postcbt.pas:AwardExperience (and CoK 115-121). Scores are strength, intelligence, wisdom, dexterity.
    [Theory]
    [InlineData(ExperienceClass.Cleric, 3, 3, 15, 3, 110)]
    [InlineData(ExperienceClass.Cleric, 3, 3, 14, 3, 100)]
    [InlineData(ExperienceClass.Fighter, 16, 3, 3, 3, 110)]
    [InlineData(ExperienceClass.Fighter, 15, 18, 18, 18, 100)]
    [InlineData(ExperienceClass.Paladin, 16, 3, 16, 3, 110)]
    [InlineData(ExperienceClass.Paladin, 18, 18, 15, 18, 100)]
    [InlineData(ExperienceClass.Ranger, 16, 16, 16, 3, 110)]
    [InlineData(ExperienceClass.Ranger, 16, 15, 16, 18, 100)]
    [InlineData(ExperienceClass.MagicUser, 3, 16, 3, 3, 110)]
    [InlineData(ExperienceClass.Thief, 3, 3, 3, 16, 110)]
    [InlineData(ExperienceClass.TwoClasses, 18, 18, 18, 18, 50)]
    [InlineData(ExperienceClass.ThreeClasses, 18, 18, 18, 18, 33)]
    [InlineData(ExperienceClass.Other, 18, 18, 18, 18, 100)]
    public void TheShareDependsOnTheClass(
        ExperienceClass which, int strength, int intelligence, int wisdom, int dexterity, long expected) =>
        Assert.Equal(expected, ExperienceShareRules.Gain(which, 100, strength, intelligence, wisdom, dexterity));
}
