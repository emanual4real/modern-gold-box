using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;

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
    public void DuelShareIsZeroForLevelZero()
    {
        // postcbt.pas:57-58: share := curChar^.levelHighest * 100.
        var character = CreateCharacter(
            1,
            CharacterClass.Fighter);
        character.Progression = new CharacterProgression
        {
            HighestLevel = 0,
        };

        Assert.Equal(
            0,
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
            new StandardItemData(0, 0, 0))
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

    [Theory]
    [InlineData(CombatOutcome.PlayerVictory, 100)]
    [InlineData(CombatOutcome.Continuing, 0)]
    [InlineData(CombatOutcome.PlayerDefeat, 0)]
    public void AwardCombatOnlyAwardsVictory(
        CombatOutcome outcome,
        int expected)
    {
        // DetermineCombatResults, postcbt.pas:196-199, awards after combatWon.
        var hero = CreateCharacter(1, CharacterClass.Fighter);
        var enemy = CreateCharacter(2, CharacterClass.Fighter);
        enemy.Progression = new() { ExperienceAward = 100 };
        enemy.Status = CreatureStatus.Dead;
        var party = new Party([hero]);
        var combatants = new[]
        {
            new CombatantState(
                hero, CombatSide.Player, new(1, 1), true),
            new CombatantState(
                enemy, CombatSide.Enemy, new(2, 1), false),
        };
        var resolution = new PostCombatResolution(
            outcome,
            PartyFled: false,
            PartyDestroyed: outcome == CombatOutcome.PlayerDefeat,
            new Dictionary<CharacterId, IReadOnlyList<EffectId>>(),
            []);

        var awards =
            PostCombatExperienceCalculator.AwardCombat(
                party,
                resolution,
                combatants,
                duel: false);

        Assert.Equal(expected, awards.Values.Sum());
        Assert.Equal(expected, hero.Progression.Experience);
    }

    [Fact]
    public void AwardCombatHonorsZoneWithholdFlag()
    {
        // AwardExperience exits when zone0.mirrorDuel is nonzero,
        // postcbt.pas:115-121.
        var hero = CreateCharacter(1, CharacterClass.Fighter);
        var enemy = CreateCharacter(2, CharacterClass.Fighter);
        enemy.Status = CreatureStatus.Dead;
        enemy.Progression = new() { ExperienceAward = 100 };
        var combatants = new[]
        {
            new CombatantState(
                hero, CombatSide.Player, new(1, 1), true),
            new CombatantState(
                enemy, CombatSide.Enemy, new(2, 1), false),
        };
        var resolution = new PostCombatResolution(
            CombatOutcome.PlayerVictory,
            false,
            false,
            new Dictionary<CharacterId, IReadOnlyList<EffectId>>(),
            []);

        var awards =
            PostCombatExperienceCalculator.AwardCombat(
                new Party([hero]),
                resolution,
                combatants,
                duel: false,
                withholdExperience: true);

        Assert.Empty(awards);
        Assert.Equal(0, hero.Progression.Experience);
    }

    [Fact]
    public void ResolvedVictorySharesOnlyAmongMembersStandingBeforeRestoration()
    {
        // postcbt.pas:205-207 counts nonAnimCount and lines 196-199 award
        // experience before survivors are restored (lines 213-251): the
        // unconscious member with hit points and the running member come
        // back okay, but the 120 is divided by 1 and only the hero gains.
        var hero = CreateCharacter(1, CharacterClass.Fighter);
        hero.Status = CreatureStatus.Okay;
        var sleeper = CreateCharacter(2, CharacterClass.Fighter);
        sleeper.Status = CreatureStatus.Unconscious;
        sleeper.InPlay = false;
        sleeper.CurrentHitPoints = 5;
        var runner = CreateCharacter(3, CharacterClass.Fighter);
        runner.Status = CreatureStatus.Running;
        runner.InPlay = false;
        var enemy = CreateCharacter(4, CharacterClass.Fighter);
        enemy.Progression = new() { ExperienceAward = 120 };
        enemy.Status = CreatureStatus.Dead;
        enemy.InPlay = false;
        var party = new Party([hero, sleeper, runner]);
        var combatants = new[]
        {
            new CombatantState(hero, CombatSide.Player, new(1, 1), true),
            new CombatantState(sleeper, CombatSide.Player, new(2, 1), true),
            new CombatantState(runner, CombatSide.Player, new(3, 1), true),
            new CombatantState(enemy, CombatSide.Enemy, new(4, 1), false),
        };

        var resolution = PostCombatResolver.Resolve(
            party,
            duel: false,
            reviveZone: false,
            combatants);
        var share = PostCombatExperienceCalculator.CalculateCombatShare(
            party,
            resolution,
            combatants,
            duel: false);
        var awards = PostCombatExperienceCalculator.AwardCombat(
            party,
            resolution,
            combatants,
            duel: false);

        Assert.Equal(CombatOutcome.PlayerVictory, resolution.Outcome);
        Assert.Equal(CreatureStatus.Okay, sleeper.Status);
        Assert.True(sleeper.InPlay);
        Assert.Equal(CreatureStatus.Okay, runner.Status);
        Assert.Equal([hero.Identity.Id], resolution.ExperienceRecipients);
        Assert.Equal(120, share);
        Assert.Equal(120, hero.Progression.Experience);
        Assert.Equal(0, sleeper.Progression.Experience);
        Assert.Equal(0, runner.Progression.Experience);
        Assert.Equal([hero.Identity.Id], awards.Keys);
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
