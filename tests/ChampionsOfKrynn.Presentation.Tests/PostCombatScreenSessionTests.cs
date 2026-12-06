using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Presentation.Combat;

namespace ChampionsOfKrynn.Presentation.Tests;

public sealed class PostCombatScreenSessionTests
{
    [Fact]
    public void ResolvesPartyAwardsExperienceAndWaitsForConfirmation()
    {
        var hero = CreateCharacter(
            1,
            "Hero",
            CreatureStatus.Okay,
            20);
        var enemy = CreateCharacter(
            2,
            "Enemy",
            CreatureStatus.Dead,
            0,
            experienceAward: 100);
        var combatants = new[]
        {
            new CombatantState(
                hero,
                CombatSide.Player,
                new(1, 1),
                isPartyMember: true),
            new CombatantState(
                enemy,
                CombatSide.Enemy,
                new(3, 1),
                isPartyMember: false),
        };
        var combat = new CombatEncounterResult(
            new(
                CombatOutcome.PlayerVictory,
                1,
                1,
                0,
                new Dictionary<CharacterId, IReadOnlyList<EffectId>>()),
            [],
            []);
        var screen = new PostCombatScreenSession(
            new Party([hero]),
            combat,
            combatants);

        Assert.Equal(
            CombatOutcome.PlayerVictory,
            screen.Resolution.Outcome);
        Assert.Equal(100, screen.ExperienceAwards[hero.Identity.Id]);
        Assert.Equal(100, hero.Progression.Experience);
        Assert.False(screen.ReturnRequested);

        screen.Activate();

        Assert.True(screen.ReturnRequested);
    }

    private static Character CreateCharacter(
        int id,
        string name,
        CreatureStatus status,
        byte hitPoints,
        ushort experienceAward = 0) =>
        new(
            new(
                new(id),
                name,
                Race.Human,
                CharacterClass.Fighter,
                0,
                0),
            new(),
            new())
        {
            Status = status,
            InPlay = status is not CreatureStatus.Dead,
            CurrentHitPoints = hitPoints,
            MaximumHitPoints = 20,
            Progression = new()
            {
                RolledHitPoints = hitPoints,
                ExperienceAward = experienceAward,
            },
        };
}
