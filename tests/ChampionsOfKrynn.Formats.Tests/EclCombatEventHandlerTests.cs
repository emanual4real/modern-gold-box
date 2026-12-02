using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Formats.Scripting;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Formats.Tests;

public sealed class EclCombatEventHandlerTests
{
    [Fact]
    public void CombatEventRunsEncounterAndReturnsOutcome()
    {
        var party = new Party([CreatePlayer()]);
        var encounter = new EclEncounterState();
        encounter.LoadMonster(7, 1, 3);
        var factory = new EclCombatEncounterFactory(
            new RecordingCatalog());
        var handler = new EclCombatEventHandler(
            party,
            encounter,
            factory,
            new FlatArena(),
            new FixedRandom());

        var response = handler.Handle(
            new(EclEventKind.Combat),
            CreateSession());

        Assert.NotNull(handler.LastEncounter);
        Assert.Equal(
            CombatOutcome.PlayerVictory,
            response?.CombatOutcome);
        Assert.Single(encounter.Monsters);
    }

    [Fact]
    public void NonCombatEventDelegatesToNextHandler()
    {
        var party = new Party([CreatePlayer()]);
        var encounter = new EclEncounterState();
        var next = new RecordingHandler();
        var handler = new EclCombatEventHandler(
            party,
            encounter,
            new EclCombatEncounterFactory(
                new RecordingCatalog()),
            new FlatArena(),
            new FixedRandom(),
            next: next);

        var response = handler.Handle(
            new(EclEventKind.Approach),
            CreateSession());

        Assert.True(next.Handled);
        Assert.Equal(
            (ushort)12,
            response?.Number);
    }

    private static Character CreatePlayer() =>
        new(
            new(
                new(100),
                "Player",
                Race.Human,
                CharacterClass.Fighter,
                0,
                0),
            new(),
            new())
        {
            Status = CreatureStatus.Okay,
            CurrentHitPoints = 20,
            MaximumHitPoints = 20,
            Progression = new()
            {
                BaseThac0 = 20,
                BaseArmorClass = 10,
                MovementBase = 12,
            },
        };

    private static EclSession CreateSession() =>
        new(
            new EclScript(
                [0x8014, 0x8014, 0x8014, 0x8014, 0x8014],
                new byte[64],
                20));

    private sealed class RecordingCatalog : IEclCreatureCatalog
    {
        public Character Create(
            byte creatureId,
            int encounterIndex) =>
            new(
                new(
                    new(1_000 + encounterIndex),
                    "Goblin",
                    Race.Monster,
                    CharacterClass.Fighter,
                    0,
                    0)
                {
                    CreatureId = creatureId,
                },
                new(),
                new())
            {
                Status = CreatureStatus.Okay,
                CurrentHitPoints = 1,
                MaximumHitPoints = 1,
                Progression = new()
                {
                    BaseThac0 = 20,
                    BaseArmorClass = 10,
                    MovementBase = 12,
                },
            };
    }

    private sealed class FixedRandom : IRandom
    {
        public int Next(
            int minimumInclusive,
            int maximumInclusive) =>
            maximumInclusive;
    }

    private sealed class FlatArena : ICombatArenaMap
    {
        public int? GetMovementCost(
            CombatPosition position) => 1;

        public int GetBlockingLevel(
            CombatPosition position) => 0;

        public int GetClearance(
            CombatPosition position) => 1;
    }

    private sealed class RecordingHandler : IEclEventHandler
    {
        public bool Handled { get; private set; }

        public EclEventResponse? Handle(
            EclEvent eclEvent,
            EclSession session)
        {
            Handled = true;
            return new(Number: 12);
        }
    }
}
