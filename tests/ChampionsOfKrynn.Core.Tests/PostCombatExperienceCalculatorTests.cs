using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Items;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class PostCombatExperienceCalculatorTests
{
    [Fact]
    public void CalculatesDuelShareFromHighestLevel()
    {
        var character = CreateCharacter(
            1,
            CharacterClass.Fighter);

        var progression = new CharacterProgression
        {
            HighestLevel = 6,
        };
        character.Progression = progression;

        Assert.Equal(
            600,
            PostCombatExperienceCalculator.CalculateDuelShare(
                character));
    }

    [Fact]
    public void CalculatesLootShareAndRecipientDivision()
    {
        var enemy = CreateCharacter(
            2,
            CharacterClass.Fighter);
        enemy.Status = CreatureStatus.Dead;
        enemy.Progression = new()
        {
            ExperienceAward = 100,
            ExperienceBonusPerHitPoint = 10,
            RolledHitPoints = 3,
        };
        var enemyState = new CombatantState(
            enemy,
            CombatSide.Enemy,
            new(1, 1),
            isPartyMember: false);
        var item = new Item(
            new(1),
            "Sword",
            new(1),
            new StandardItemData(0, new(0), 0))
        {
            Plus = 2,
        };

        var share =
            PostCombatExperienceCalculator.CalculateLootShare(
                [enemyState],
                new(100, 20, 10, 1, 1, 1, 1),
                [item],
                survivingRecipientCount: 2);

        Assert.Equal(1693, share);
    }

    [Fact]
    public void AwardsPrimeAbilityAndMultiClassShares()
    {
        var fighter = CreateCharacter(
            1,
            CharacterClass.Fighter);
        fighter.Abilities[Ability.Strength] =
            new(16, 16);
        var dual = CreateCharacter(
            2,
            CharacterClass.ClericFighter);
        var party = new Party([fighter, dual]);

        var awards =
            PostCombatExperienceCalculator.Award(
                party,
                100,
                withholdExperience: false);

        Assert.Equal(110, awards[fighter.Identity.Id]);
        Assert.Equal(50, awards[dual.Identity.Id]);
        Assert.Equal(110, fighter.Progression.Experience);
        Assert.Equal(50, dual.Progression.Experience);
    }

    [Fact]
    public void AnimatedAndOutOfPlayMembersReceiveNoAward()
    {
        var animated = CreateCharacter(
            1,
            CharacterClass.Thief);
        animated.Status = CreatureStatus.Animated;
        var defeated = CreateCharacter(
            2,
            CharacterClass.Thief);
        defeated.InPlay = false;
        var party = new Party([animated, defeated]);

        var awards =
            PostCombatExperienceCalculator.Award(
                party,
                100,
                withholdExperience: false);

        Assert.Empty(awards);
    }

    private static Character CreateCharacter(
        int id,
        CharacterClass characterClass) =>
        new(
            new(
                new(id),
                $"Member{id}",
                Race.Human,
                characterClass,
                0,
                0),
            new(),
            new());
}
