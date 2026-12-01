using ChampionsOfKrynn.Formats.Scripting;
using ModernGoldBox.Engine;
using ChampionsOfKrynn.Formats.Maps;

namespace ChampionsOfKrynn.Formats.Tests;

public sealed class EclScriptCoordinatorTests
{
    [Fact]
    public void ExecuteNextAdvancesClock()
    {
        var clock = new GameClock();
        var session = CreateSession([0x34, 0, 5, 0, 3]);
        var coordinator = new EclScriptCoordinator(
            new(new FixedRandom()),
            clock);

        coordinator.ExecuteNext(session);

        Assert.Equal(5, clock[GameClockUnit.Hour]);
    }

    [Fact]
    public void RunAdvancesClockAndRoutesEventsInOrder()
    {
        var clock = new GameClock();
        var session = CreateSession(
        [
            0x34, 0, 5, 0, 3,
            0x0E, 0, 121,
            0x00,
        ]);
        var handler = new RecordingHandler();
        var coordinator = new EclScriptCoordinator(
            new(new FixedRandom()),
            clock,
            handler);

        var result = coordinator.Run(session);

        Assert.True(result.Stopped);
        Assert.Equal(3, result.InstructionsExecuted);
        Assert.Equal(5, clock[GameClockUnit.Hour]);
        Assert.Equal([EclEventKind.Picture], handler.Events);
    }

    [Fact]
    public void ExecuteNextRequiresHandlerForEvent()
    {
        var session = CreateSession([0x0E, 0, 121]);
        var coordinator = new EclScriptCoordinator(
            new(new FixedRandom()),
            new GameClock());

        var error = Assert.Throws<InvalidOperationException>(
            () => coordinator.ExecuteNext(session));

        Assert.Contains("handler", error.Message);
    }

    [Fact]
    public void RunRejectsNonTerminatingScriptAtLimit()
    {
        var session = CreateSession([0x01, 2, 0x14, 0x80]);
        var coordinator = new EclScriptCoordinator(
            new(new FixedRandom()),
            new GameClock());

        var error = Assert.Throws<InvalidOperationException>(
            () => coordinator.Run(session, 3));

        Assert.Contains("limit", error.Message);
    }

    [Fact]
    public void CoordinatorWritesNumericInputResponse()
    {
        var session = CreateSession(
        [
            0x0F, 0, 0, 2, 0x00, 0x4B,
        ]);
        var coordinator = new EclScriptCoordinator(
            new(new FixedRandom()),
            new GameClock(),
            new ResponseHandler(new(Number: 42)));

        coordinator.ExecuteNext(session);

        Assert.Equal(42, session.Memory.ReadWord(0x4B00));
    }

    [Fact]
    public void CoordinatorWritesEmptyStringAsSpaceAndTerminator()
    {
        var session = CreateSession(
        [
            0x10, 0, 0, 2, 0x00, 0x4B,
        ]);
        var coordinator = new EclScriptCoordinator(
            new(new FixedRandom()),
            new GameClock(),
            new ResponseHandler(new(Text: string.Empty)));

        coordinator.ExecuteNext(session);

        Assert.Equal(' ', session.Memory.ReadWord(0x4B00));
        Assert.Equal(0, session.Memory.ReadWord(0x4B01));
    }

    [Fact]
    public void CoordinatorRejectsStringInputOverFortyCharacters()
    {
        var session = CreateSession(
        [
            0x10, 0, 0, 2, 0x00, 0x4B,
        ]);
        var coordinator = new EclScriptCoordinator(
            new(new FixedRandom()),
            new GameClock(),
            new ResponseHandler(new(Text: new string('A', 41))));

        var error = Assert.Throws<InvalidOperationException>(
            () => coordinator.ExecuteNext(session));

        Assert.Contains("40-character", error.Message);
    }

    [Fact]
    public void CoordinatorWritesHorizontalMenuSelection()
    {
        var session = CreateSession(
        [
            0x2B,
            2, 0x00, 0x4B,
            0, 2,
            0x80, 1, 0x02,
            0x80, 1, 0x00,
        ]);
        var coordinator = new EclScriptCoordinator(
            new(new FixedRandom()),
            new GameClock(),
            new ResponseHandler(new(Number: 1)));

        var result = coordinator.ExecuteNext(session);

        Assert.Equal(1, session.Memory.ReadWord(0x4B00));
        Assert.Equal(2, result.Event?.Options?.Count);
    }

    [Fact]
    public void CoordinatorMovesOwnedExplorationState()
    {
        var map = new GeoMap(
            new byte[256],
            new byte[256],
            new byte[256],
            new byte[256]);
        var state = new ExplorationMapState(
            map,
            0,
            0,
            MapFacing.North);
        var session = CreateSession([0x2D, 2, 0x1E, 0xC0]);
        var coordinator = new EclScriptCoordinator(
            new(new FixedRandom()),
            new GameClock(),
            mapState: state);

        coordinator.ExecuteNext(session);

        Assert.Equal(15, state.Y);
    }

    [Fact]
    public void EncounterHandlerCapsMonsterCountAndApproaches()
    {
        var encounter = new EclEncounterState();
        var handler = new EclEncounterEventHandler(encounter, view3d: false);
        var session = CreateSession(
        [
            0x0B, 0, 7, 0, 200, 0, 3,
            0x0C, 0, 5, 0, 9, 0, 6,
            0x0D,
            0x0D,
        ]);
        var coordinator = new EclScriptCoordinator(
            new(new FixedRandom()),
            new GameClock(),
            handler);

        coordinator.ExecuteNext(session);
        coordinator.ExecuteNext(session);
        coordinator.ExecuteNext(session);
        coordinator.ExecuteNext(session);

        var monster = Assert.Single(encounter.Monsters);
        Assert.Equal(63, encounter.CreatureCount);
        Assert.Equal(63, monster.Count);
        Assert.Equal(0, encounter.Distance);
    }

    [Fact]
    public void EncounterSetupUsesOpenMapDistance()
    {
        var walls = new byte[256];
        walls[15 * 16] = 0xF0;
        var map = new ExplorationMapState(
            new GeoMap(
                walls,
                new byte[256],
                new byte[256],
                new byte[256]),
            0,
            0,
            MapFacing.North);
        var encounter = new EclEncounterState();
        var handler = new EclEncounterEventHandler(
            encounter,
            view3d: true,
            mapState: map);
        var session = CreateSession([0x0C, 0, 5, 0, 9, 0, 6]);
        var coordinator = new EclScriptCoordinator(
            new(new FixedRandom()),
            new GameClock(),
            handler);

        coordinator.ExecuteNext(session);

        Assert.Equal(1, map.MaximumOpenDistance());
        Assert.Equal(1, encounter.Distance);
        Assert.Equal(9, encounter.RequestedDistance);
    }

    private static EclSession CreateSession(byte[] instructions)
    {
        const int headerLength = 20;
        var code = new byte[0x30];
        Array.Copy(instructions, 0, code, headerLength, instructions.Length);
        return new EclSession(
            new EclScript(
                [0x8014, 0x8014, 0x8014, 0x8014, 0x8014],
                code,
                headerLength));
    }

    private sealed class RecordingHandler : IEclEventHandler
    {
        public List<EclEventKind> Events { get; } = [];

        public EclEventResponse? Handle(
            EclEvent eclEvent,
            EclSession session)
        {
            Events.Add(eclEvent.Kind);
            return null;
        }
    }

    private sealed class FixedRandom : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            minimumInclusive;
    }

    private sealed class ResponseHandler(EclEventResponse response)
        : IEclEventHandler
    {
        public EclEventResponse? Handle(
            EclEvent eclEvent,
            EclSession session) =>
            response;
    }
}
