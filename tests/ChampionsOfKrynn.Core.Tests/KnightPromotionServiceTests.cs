using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class KnightPromotionServiceTests
{
    // chargen.pas:1940-1941: the Sword needs Knight level 3 and
    // classProgression[4].nextLevelXp[3], which is 12000 (gdconsts.pas:1054;
    // the array starts at level 2, types.pas:75).
    [Theory]
    [InlineData(2, 12000, KnightPromotionEligibility.Inexperienced)]
    [InlineData(3, 11999, KnightPromotionEligibility.Inexperienced)]
    [InlineData(3, 12000, KnightPromotionEligibility.Qualified)]
    public void SwordEligibilityUsesLevelExperienceAndRequirements(
        sbyte level,
        int experience,
        KnightPromotionEligibility expected)
    {
        var knight = CreateKnight(level, experience, 1);
        SetAbilities(knight, [12, 9, 13, 9, 10, 3]);

        Assert.Equal(expected, CreateService().Eligibility(knight));
    }

    // chargen.pas:1960-1961: the Rose needs Knight level 4 and
    // classProgression[5].nextLevelXp[4], which is 27000 (gdconsts.pas:1057).
    [Theory]
    [InlineData(3, 27000, KnightPromotionEligibility.Inexperienced)]
    [InlineData(4, 26999, KnightPromotionEligibility.Inexperienced)]
    [InlineData(4, 27000, KnightPromotionEligibility.Qualified)]
    public void RoseEligibilityUsesLevelAndExperience(
        sbyte level,
        int experience,
        KnightPromotionEligibility expected)
    {
        var knight = CreateKnight(level, experience, 2);
        SetAbilities(knight, [15, 10, 13, 12, 15, 3]);

        Assert.Equal(expected, CreateService().Eligibility(knight));
    }

    [Fact]
    public void RoseUsesDistinctHigherRequirements()
    {
        var knight = CreateKnight(4, 27000, 2);
        SetAbilities(knight, [12, 9, 13, 9, 10, 3]);

        Assert.Equal(
            KnightPromotionEligibility.Unqualified,
            CreateService().Eligibility(knight));

        SetAbilities(knight, [15, 10, 13, 12, 15, 3]);
        Assert.Equal(
            KnightPromotionEligibility.Qualified,
            CreateService().Eligibility(knight));
    }

    [Fact]
    public void NonKnightAndRoseAreUnavailable()
    {
        var nonKnight = CreateKnight(0, 999999, 1);
        var rose = CreateKnight(10, 999999, 3);

        Assert.Equal(
            KnightPromotionEligibility.Unavailable,
            CreateService().Eligibility(nonKnight));
        Assert.Equal(
            KnightPromotionEligibility.Unavailable,
            CreateService().Eligibility(rose));
    }

    // chargen.pas:1887-1893 compares experience with the new order's
    // threshold for the current level: Sword level 3 is 12000 and level 4 is
    // 24000 (gdconsts.pas:1054); Rose level 4 is 27000 (gdconsts.pas:1057).
    [Theory]
    [InlineData(1, 3, 12000, false)]
    [InlineData(1, 4, 23999, true)]
    [InlineData(1, 4, 24000, false)]
    [InlineData(2, 4, 26999, true)]
    [InlineData(2, 4, 27000, false)]
    public void LosesLevelOnlyBelowTheNewOrdersThreshold(
        byte order,
        sbyte level,
        int experience,
        bool expectedLoss)
    {
        var character = CreateKnight(level, experience, order);

        var lostLevel = CreateService().Advance(character);

        Assert.Equal(expectedLoss, lostLevel);
        Assert.Equal(order + 1, character.Identity.KnightOrder);
        Assert.Equal(
            expectedLoss ? level - 1 : level,
            character.Progression.ClassLevels[7]);
    }

    // chargen.pas:1894-1900: a level-4 Knight loses 40 div 5 rolled hit
    // points, and the maximum also loses the Constitution 16 bonus of 2
    // (chargen.pas:846).
    [Fact]
    public void RollsBackLevelAndHpForLowExperience()
    {
        var character = CreateKnight(4, 23999, 1);

        var lostLevel = CreateService().Advance(character);

        Assert.True(lostLevel);
        Assert.Equal(3, character.Progression.ClassLevels[7]);
        Assert.Equal(32, character.Progression.RolledHitPoints);
        Assert.Equal(30, character.MaximumHitPoints);
        Assert.Equal(30, character.CurrentHitPoints);
        Assert.Equal(2, character.Identity.KnightOrder);
    }

    [Fact]
    public void KeepsHitPointsWhenNoLevelIsLost()
    {
        var character = CreateKnight(3, 12000, 1);

        Assert.False(CreateService().Advance(character));

        Assert.Equal(40, character.Progression.RolledHitPoints);
        Assert.Equal(40, character.MaximumHitPoints);
        Assert.Equal(35, character.CurrentHitPoints);
    }

    private static KnightPromotionService CreateService() =>
        new(new CharacterDerivedStatCalculator(
            new ItemClassMaskCatalog([])));

    private static Character CreateKnight(
        sbyte level,
        int experience,
        byte order)
    {
        var character = new Character(
            new(
                new(1),
                "Knight",
                Race.Human,
                CharacterClass.Knight,
                0,
                0)
            {
                KnightOrder = order,
            },
            new(),
            new());
        character.Abilities[Ability.Constitution] = new(16, 16);
        character.Progression.SetClassLevel(7, level);
        character.Progression.Experience = experience;
        character.Progression.RolledHitPoints = 40;
        character.MaximumHitPoints = 40;
        character.CurrentHitPoints = 35;
        return character;
    }

    private static void SetAbilities(
        Character character,
        ReadOnlySpan<byte> values)
    {
        for (var index = 0; index < 6; index++)
        {
            character.Abilities[(Ability)index] =
                new(values[index], values[index]);
        }
    }
}
