using ModernGoldBox.Scripting;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Game;
using ChampionsOfKrynn.Formats.Maps;
using ChampionsOfKrynn.Formats.Scripting;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Formats.Tests;

// Expectations come from eclvm.pas:EclEncounter, lines 1235-1416.
public sealed class EclEncounterMenuHandlerTests
{
    private const ushort ResultAddress = 0x7F79;

    [Fact]
    public void SetupWritesTheRequestAndTheCappedDistance()
    {
        // Lines 1262 and 1269-1271: distReq keeps the wanted 2, and a
        // wall ahead (eclmenu.pas:MaxMonsterDist) caps monsterDist at 0.
        var walls = new byte[256];
        walls[5 * 16 + 5] = 0x10;
        var (handler, state, session, interaction) = Begin(
            reactions: [1, 1, 1, 1, 1],
            view3d: true,
            northEastWalls: walls);

        Assert.Equal(EclEventKind.EncounterMenu, interaction.EclEvent.Kind);
        Assert.Equal(
            2,
            session.Memory.ReadWord(
                KrynnZone1Registers.EncounterDistanceRequest));
        Assert.Equal(
            0,
            session.Memory.ReadWord(KrynnZone1Registers.EncounterDistance));
        Assert.Equal(0, state.Distance);
        Assert.Equal(
            ["COMBAT", "WAIT", "FLEE", "PARLAY"],
            handler.ActiveMenu?.Options);
        Assert.Equal("NEAR", handler.ActiveMenu?.Message);
    }

    [Fact]
    public void OutsideThe3dViewTheOpenDistanceIsTwo()
    {
        // eclmenu.pas:MaxMonsterDist, lines 343-351; menu, lines 1310-1311.
        var (handler, state, _, _) = Begin(
            reactions: [1, 1, 1, 1, 1],
            view3d: false);

        Assert.Equal(2, state.Distance);
        Assert.Equal(
            ["COMBAT", "WAIT", "FLEE", "PARLAY"],
            handler.ActiveMenu?.Options);
    }

    [Fact]
    public void ApproachLowersTheZoneDistanceUntilParlay()
    {
        // Reaction 4 (lines 1396-1406): Advance approaches, then at
        // distance 0 the fourth entry is PARLAY and answers 3.
        var (handler, state, session, interaction) = Begin(
            reactions: [4, 4, 4, 4, 4],
            view3d: true);
        Assert.Equal(
            ["COMBAT", "WAIT", "FLEE", "ADVANCE"],
            handler.ActiveMenu?.Options);

        var first = handler.AnswerMenu(session, 3);
        Assert.True(first.Repeat);
        Assert.Equal(1, state.Distance);
        Assert.Equal(
            1,
            session.Memory.ReadWord(KrynnZone1Registers.EncounterDistance));
        Assert.Equal("MIDDLE", handler.ActiveMenu?.Message);

        handler.AnswerMenu(session, 3);
        Assert.Equal(0, state.Distance);
        Assert.Equal(
            ["COMBAT", "WAIT", "FLEE", "PARLAY"],
            handler.ActiveMenu?.Options);

        var last = handler.AnswerMenu(session, 3);
        Assert.False(last.Repeat);
        Assert.Equal(EncounterMenu.Parlay, last.Result);
        Assert.Null(handler.ActiveMenu);

        Resume(handler, session, interaction, last);
        Assert.Equal(3, session.Memory.ReadWord(ResultAddress));
        Assert.True(session.State.Stopped);
    }

    [Fact]
    public void ANoResultEndingLeavesTheAddressAlone()
    {
        // Lines 1317-1410: reaction 5 matches no case; nothing is written.
        var (handler, _, session, interaction) = Begin(
            reactions: [5, 5, 5, 5, 5],
            view3d: true);
        session.Memory.WriteWord(ResultAddress, 0x1234);

        var step = handler.AnswerMenu(session, 0);
        Resume(handler, session, interaction, step);

        Assert.Equal(0x1234, session.Memory.ReadWord(ResultAddress));
    }

    [Fact]
    public void FleeUsesTheMovementTakenBeforeTheMenu()
    {
        // Line 1258 (MoveExtremes) and lines 1318-1324: reaction 0 lets
        // the party flee when its slowest movement reaches argument 13 (9).
        var (handler, _, session, interaction) = Begin(
            reactions: [0, 0, 0, 0, 0],
            view3d: true,
            movements: [9, 12]);

        var step = handler.AnswerMenu(session, 2);
        Resume(handler, session, interaction, step);

        Assert.Equal(
            EncounterMenu.PartyFlees,
            session.Memory.ReadWord(ResultAddress));
    }

    private static void Resume(
        EclEncounterEventHandler handler,
        EclSession session,
        EclInteractionRequiredException interaction,
        EncounterMenuStep step) =>
        new EclScriptCoordinator(
            new(new FixedRandom()),
            new GameClock(),
            handler).Resume(
            session,
            interaction.EclEvent,
            new(Number: step.Result));

    // view3d.pas:GetWallType, lines 248-252, and eclmenu.pas:355-367: the look ahead from the top row is off the map.
    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 2)]
    public void TheLookAheadFindsNoWallOffTheMapWhileScript0Or80IsLoaded(bool outsideIsEmpty, byte distance)
    {
        // A wall on the north side of the bottom row, which the edge wraps to.
        var walls = new byte[256];
        walls[(15 * 16) + 5] = 0x10;
        var map = new ExplorationMapState(
            new GeoMap(walls, new byte[256], new byte[256], new byte[256]), 5, 0, MapFacing.North)
        {
            OutsideIsEmpty = () => outsideIsEmpty,
        };

        Assert.Equal(distance, map.MaximumOpenDistance());
    }

    private static (
        EclEncounterEventHandler Handler,
        EclEncounterState State,
        EclSession Session,
        EclInteractionRequiredException Interaction) Begin(
        byte[] reactions,
        bool view3d,
        byte[]? northEastWalls = null,
        byte[]? movements = null)
    {
        var party = new Party(
            (movements ?? [12]).Select((movement, index) =>
            {
                var member = new Character(
                    new(new(index + 1), $"M{index}", Race.Human,
                        CharacterClass.Fighter, 0, 0),
                    new(),
                    new());
                member.Runtime.CurrentMovement = movement;
                return member;
            }));
        var map = new ExplorationMapState(
            new GeoMap(
                northEastWalls ?? new byte[256],
                new byte[256],
                new byte[256],
                new byte[256]),
            5,
            5,
            MapFacing.North);
        var state = new EclEncounterState();
        var handler = new EclEncounterEventHandler(
            state,
            view3d,
            map,
            new InteractionHandler(),
            party);
        // ENCOUNTER: sprite, wanted distance 2, picture, result address
        // (type 1), five reactions, three string addresses, flee movements
        // 9 and 12; then EXIT.
        var code = new List<byte>
        {
            0x29, 0, 0x23, 0, 2, 0, 0x29, 1, 0x79, 0x7F,
        };
        foreach (var reaction in reactions)
        {
            code.AddRange([0, reaction]);
        }
        code.AddRange([0x81, 0x10, 0x4B, 0x81, 0x20, 0x4B, 0x81, 0x30, 0x4B]);
        code.AddRange([0, 9, 0, 12, 0x00]);
        const int headerLength = 20;
        var bytes = new byte[0x60];
        code.ToArray().CopyTo(bytes, headerLength);
        var session = new EclSession(
            new EclScript(
                [0x8014, 0x8014, 0x8014, 0x8014, 0x8014],
                bytes,
                headerLength));
        session.Memory.WriteString(0x4B10, "NEAR");
        session.Memory.WriteString(0x4B20, "MIDDLE");
        session.Memory.WriteString(0x4B30, "FAR");
        var interaction = Assert.Throws<EclInteractionRequiredException>(
            () => new EclScriptCoordinator(
                new(new FixedRandom()),
                new GameClock(),
                handler).Run(session));
        return (handler, state, session, interaction);
    }

    private sealed class InteractionHandler : IEclEventHandler
    {
        public EclEventResponse? Handle(
            EclEvent eclEvent,
            EclSession session) =>
            throw new EclInteractionRequiredException(eclEvent, session);
    }

    private sealed class FixedRandom : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            minimumInclusive;
    }
}
