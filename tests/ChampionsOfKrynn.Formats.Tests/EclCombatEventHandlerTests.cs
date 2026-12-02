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
            new FixedRandom(),
            (_, _) => new(1, 1),
            index => new(3 + index, 1),
            combatant => combatant.IsPartyMember
                ? new(2, 1, 8)
                : new(2, 1, 4));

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
    public void UsesCallerPartyPlacementAndWeaponResolution()
    {
        var party = new Party(
        [
            CreatePlayer(1),
            CreatePlayer(2),
        ]);
        var encounter = new EclEncounterState();
        encounter.LoadMonster(7, 1, 3);
        var positions = new List<CombatPosition>();
        var weapons = new List<CombatantState>();
        var handler = new EclCombatEventHandler(
            party,
            encounter,
            new EclCombatEncounterFactory(
                new RecordingCatalog()),
            new FlatArena(),
            new FixedRandom(),
            (_, index) =>
            {
                var position = new CombatPosition(
                    1,
                    1 + index);
                positions.Add(position);
                return position;
            },
            index => new(3 + index, 1),
            combatant =>
            {
                weapons.Add(combatant);
                return combatant.IsPartyMember
                    ? new(2, 1, 8)
                    : new(2, 1, 4);
            });

        var response = handler.Handle(
            new(EclEventKind.Combat),
            CreateSession());

        Assert.Equal(
            CombatOutcome.PlayerVictory,
            response?.CombatOutcome);
        Assert.Equal(
            [new(1, 1), new(1, 2)],
            positions);
        Assert.Equal(3, weapons.Count);
        Assert.All(
            weapons,
            combatant => Assert.NotNull(
                combatant.PrimaryWeapon));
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
            (_, _) => new(1, 1),
            index => new(3 + index, 1),
            combatant => combatant.IsPartyMember
                ? new(2, 1, 8)
                : new(2, 1, 4),
            next: next);

        var response = handler.Handle(
            new(EclEventKind.Approach),
            CreateSession());

        Assert.True(next.Handled);
        Assert.Equal(
            (ushort)12,
            response?.Number);
    }

    private static Character CreatePlayer(int id = 100) =>
        new(
            new(
                new(id),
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

        public bool IsStinkingCloud(
            CombatPosition position) => false;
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
