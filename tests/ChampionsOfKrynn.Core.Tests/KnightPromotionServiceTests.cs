using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class KnightPromotionServiceTests
{
    [Theory]
    [InlineData(2, 45000, KnightPromotionEligibility.Inexperienced)]
    [InlineData(3, 44999, KnightPromotionEligibility.Inexperienced)]
    [InlineData(3, 45000, KnightPromotionEligibility.Qualified)]
    public void SwordEligibilityUsesLevelExperienceAndRequirements(
        sbyte level,
        int experience,
        KnightPromotionEligibility expected)
    {
        var knight = CreateKnight(level, experience, 1);
        SetAbilities(knight, [12, 9, 13, 9, 10, 3]);

        Assert.Equal(expected, CreateService().Eligibility(knight));
    }

    [Fact]
    public void RoseUsesDistinctHigherRequirements()
    {
        var knight = CreateKnight(4, 125000, 2);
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

    [Fact]
    public void AdvancesOrderWithoutRollbackWhenExperienceIsSufficient()
    {
        var character = CreateKnight(3, 45000, 1);

        var lostLevel = CreateService().Advance(character);

        Assert.False(lostLevel);
        Assert.Equal(2, character.Identity.KnightOrder);
        Assert.Equal(3, character.Progression.ClassLevels[7]);
        Assert.Equal(40, character.MaximumHitPoints);
    }

    [Fact]
    public void RollsBackLevelAndHpForLowExperience()
    {
        var character = CreateKnight(3, 44999, 1);

        var lostLevel = CreateService().Advance(character);

        Assert.True(lostLevel);
        Assert.Equal(2, character.Progression.ClassLevels[7]);
        Assert.Equal(30, character.Progression.RolledHitPoints);
        Assert.Equal(28, character.MaximumHitPoints);
        Assert.Equal(28, character.CurrentHitPoints);
        Assert.Equal(2, character.Identity.KnightOrder);
    }

    [Fact]
    public void CrownAndSwordUseTheirDistinctTables()
    {
        var crown = CreateKnight(3, 44999, 1);
        var sword = CreateKnight(3, 59999, 2);

        Assert.True(CreateService().Advance(crown));
        Assert.True(CreateService().Advance(sword));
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
