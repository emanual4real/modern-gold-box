using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Formats.Scripting;
using ChampionsOfKrynn.Presentation.Combat;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Presentation.Tests;

public sealed class CombatScreenSessionTests
{
    [Fact]
    public void RunsEncounterAndRequiresExplicitReturn()
    {
        var player = CreateCharacter(
            1,
            "Hero",
            Race.Human,
            20);
        var encounter = new EclEncounterState();
        encounter.LoadMonster(7, 1, 3);
        var screen = new CombatScreenSession(
            new Party([player]),
            encounter,
            new CreatureCatalog(),
            new FixedRandom(20));

        screen.Activate();

        var result = Assert.IsType<CombatEncounterResult>(
            screen.Result);
        Assert.NotEqual(
            CombatOutcome.Continuing,
            result.Outcome.Outcome);
        Assert.False(screen.ReturnRequested);
        Assert.NotNull(screen.Outcome);

        screen.Activate();

        Assert.True(screen.ReturnRequested);
    }

    private static Character CreateCharacter(
        int id,
        string name,
        Race race,
        byte hitPoints) =>
        new(
            new(
                new(id),
                name,
                race,
                CharacterClass.Fighter,
                0,
                0),
            new(),
            new())
        {
            Status = CreatureStatus.Okay,
            CurrentHitPoints = hitPoints,
            MaximumHitPoints = hitPoints,
            Progression = new()
            {
                BaseThac0 = 10,
                BaseArmorClass = 5,
                MovementBase = 12,
                RolledHitPoints = hitPoints,
            },
        };

    private sealed class CreatureCatalog : IEclCreatureCatalog
    {
        public Character Create(
            byte creatureId,
            int encounterIndex) =>
            CreateCharacter(
                1_000 + encounterIndex,
                "Goblin",
                Race.Monster,
                1);
    }

    private sealed class FixedRandom(int value) : IRandom
    {
        public int Next(
            int minimumInclusive,
            int maximumInclusive) =>
            Math.Clamp(
                value,
                minimumInclusive,
                maximumInclusive);
    }
}
