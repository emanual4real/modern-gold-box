using ChampionsOfKrynn.Formats.Maps;
using ChampionsOfKrynn.Formats.Scripting;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Exploration;
using ModernGoldBox.Engine;
using ModernGoldBox.Formats;

namespace ChampionsOfKrynn.Formats.Tests;

public sealed class GeoMapCodecTests
{
    [Fact]
    public void RoundTripsFourPlaneMap()
    {
        var data = Enumerable.Range(0, GeoMapCodec.SerializedLength)
            .Select(value => (byte)value)
            .ToArray();
        var codec = new GeoMapCodec();

        var map = codec.Read(data);
        var output = codec.Write(map);

        Assert.Equal(data, output);
        Assert.Equal(GeoMapCodec.PlaneLength, map.NorthEastWalls.Length);
        Assert.Equal(GeoMapCodec.PlaneLength, map.Barriers.Length);
    }

    [Fact]
    public void RejectsTruncatedMap()
    {
        var error = Assert.Throws<InvalidDataException>(
            () => new GeoMapCodec().Read(new byte[GeoMapCodec.SerializedLength - 1]));

        Assert.Contains("exactly", error.Message);
    }

    [Fact]
    public void ReadsGeoMapFromDaxPayloadAfterTwoByteHeader()
    {
        var mapData = Enumerable.Range(0, GeoMapCodec.SerializedLength)
            .Select(value => (byte)value)
            .ToArray();
        var payload = new byte[DaxGeoMapCodec.DaxPayloadLength];
        mapData.CopyTo(payload, 2);
        var archive = CreateDaxArchive(12, payload);

        var map = new DaxGeoMapCodec().Read(archive, 12);

        Assert.Equal(mapData, new GeoMapCodec().Write(map));
    }

    [Fact]
    public void RejectsWrongSizedGeoDaxEntry()
    {
        var archive = CreateDaxArchive(
            12,
            new byte[DaxGeoMapCodec.DaxPayloadLength - 1]);

        var error = Assert.Throws<InvalidDataException>(
            () => new DaxGeoMapCodec().Read(archive, 12));

        Assert.Contains("1026", error.Message);
    }

    [Fact]
    public void ExplorationStateWrapsMovementAndReadsCardinalWalls()
    {
        var northEast = new byte[GeoMapCodec.PlaneLength];
        var southWest = new byte[GeoMapCodec.PlaneLength];
        var events = new byte[GeoMapCodec.PlaneLength];
        var barriers = new byte[GeoMapCodec.PlaneLength];
        northEast[15] = 0xB2;
        southWest[15] = 0xD4;
        events[255] = 9;
        barriers[15] = 0xE4;
        var map = new GeoMap(
            northEast,
            southWest,
            events,
            barriers);
        var state = new ExplorationMapState(
            map,
            15,
            0,
            MapFacing.North);

        Assert.Equal(11, state.WallAhead);
        Assert.Equal(2, state.GetWallType(MapFacing.East));
        Assert.Equal(13, state.GetWallType(MapFacing.South));
        Assert.Equal(4, state.GetWallType(MapFacing.West));
        Assert.Equal(0, state.GetBarrierType(MapFacing.North));
        Assert.Equal(3, state.GetBarrierType(MapFacing.West));
        state.MoveForward();
        Assert.Equal(15, state.Y);
        Assert.Equal(9, state.Event);
    }

    [Theory]
    // explore.pas:MoveForward, lines 229-259: the flag is set only when
    // the barrier ahead is passable and the step leaves the map; the
    // party stays on the edge.
    [InlineData(5, 0, MapFacing.North, true)]
    [InlineData(15, 5, MapFacing.East, true)]
    [InlineData(5, 15, MapFacing.South, true)]
    [InlineData(0, 5, MapFacing.West, true)]
    [InlineData(5, 5, MapFacing.North, false)]
    public void CheckLeaveMapFlagsAStepOffTheMap(
        int x,
        int y,
        MapFacing facing,
        bool expected)
    {
        var map = new GeoMap(
            new byte[GeoMapCodec.PlaneLength],
            new byte[GeoMapCodec.PlaneLength],
            new byte[GeoMapCodec.PlaneLength],
            new byte[GeoMapCodec.PlaneLength]);
        var state = new ExplorationMapState(map, x, y, facing);

        Assert.Equal(expected, state.CheckLeaveMap());
        Assert.Equal(expected, state.LeaveMap);
        Assert.Equal((x, y), (state.X, state.Y));
    }

    [Fact]
    public void CheckLeaveMapClearsTheFlagAtAnImpassableBarrier()
    {
        // Line 239: barrier type 0 skips the edge test after line 238
        // cleared the flag.
        var walls = new byte[GeoMapCodec.PlaneLength];
        walls[0] = 0x10;
        var map = new GeoMap(
            walls,
            new byte[GeoMapCodec.PlaneLength],
            new byte[GeoMapCodec.PlaneLength],
            new byte[GeoMapCodec.PlaneLength]);
        var state = new ExplorationMapState(map, 0, 0, MapFacing.West);
        Assert.True(state.CheckLeaveMap());
        state.TurnRight();

        Assert.False(state.CheckLeaveMap());
        Assert.False(state.LeaveMap);
    }

    [Fact]
    public void TryMoveForwardClampsAtEdgeAndSignalsLeaveMap()
    {
        var walls = new byte[GeoMapCodec.PlaneLength];
        walls[0] = 0xF0;
        var barriers = new byte[GeoMapCodec.PlaneLength];
        barriers[0] = 1;
        var map = new GeoMap(
            walls,
            new byte[GeoMapCodec.PlaneLength],
            new byte[GeoMapCodec.PlaneLength],
            barriers);
        var state = new ExplorationMapState(
            map,
            0,
            0,
            MapFacing.North);

        var result = state.TryMoveForward();

        Assert.False(result.Moved);
        Assert.True(result.LeaveMap);
        Assert.Equal(0, result.Y);
        Assert.True(state.LeaveMap);
    }

    [Fact]
    public void TryMoveForwardDoesNotCrossBlockedBarrier()
    {
        var walls = new byte[GeoMapCodec.PlaneLength];
        walls[0] = 0x10;
        var barriers = new byte[GeoMapCodec.PlaneLength];
        var map = new GeoMap(
            walls,
            new byte[GeoMapCodec.PlaneLength],
            new byte[GeoMapCodec.PlaneLength],
            barriers);
        var state = new ExplorationMapState(
            map,
            0,
            0,
            MapFacing.North);

        var result = state.TryMoveForward();

        Assert.False(result.Moved);
        Assert.False(result.LeaveMap);
        Assert.Equal(0, state.Y);
    }

    [Fact]
    public void OpensBothSidesOfBarrierAhead()
    {
        var walls = new byte[GeoMapCodec.PlaneLength];
        walls[0] = 0x0A;
        var map = new GeoMap(
            walls,
            walls,
            new byte[GeoMapCodec.PlaneLength],
            new byte[GeoMapCodec.PlaneLength]);
        var state = new ExplorationMapState(
            map,
            0,
            0,
            MapFacing.North);

        state.OpenBarrierAhead();

        Assert.Equal(1, state.GetBarrierType());
        Assert.Equal(
            1,
            new ExplorationMapState(
                state.Map,
                0,
                15,
                MapFacing.South).GetBarrierType());
    }

    [Fact]
    public void PickLockServiceOpensBarrierOnlyOnSuccess()
    {
        var walls = new byte[GeoMapCodec.PlaneLength];
        walls[0] = 0x02;
        var mapState = new ExplorationMapState(
            new GeoMap(
                walls,
                walls,
                new byte[GeoMapCodec.PlaneLength],
                new byte[GeoMapCodec.PlaneLength]),
            0,
            0,
            MapFacing.North);
        var member = new Character(
            new CharacterIdentity(
                new(1),
                "Thief",
                Race.Human,
                CharacterClass.Thief,
                0,
                0),
            new(),
            new());
        member.Runtime.SetThiefSkill(1, 100);
        var service = new ExplorationDoorCommandService(
            new(new FixedRandom(100)),
            new(new FixedRandom(1)),
            new(),
            mapState);

        var result = service.PickLock(new([member]));

        Assert.True(result.Opened);
        Assert.Equal(1, result.SuccessfulMemberId);
        Assert.Equal(1, mapState.GetBarrierType());
    }

    [Fact]
    public void MoveServiceAdvancesMinuteOrTenMinuteUnit()
    {
        var map = new GeoMap(
            new byte[GeoMapCodec.PlaneLength],
            new byte[GeoMapCodec.PlaneLength],
            new byte[GeoMapCodec.PlaneLength],
            new byte[GeoMapCodec.PlaneLength]);
        var mapState = new ExplorationMapState(
            map,
            1,
            1,
            MapFacing.South);
        var clock = new GameClock();
        var service = new ExplorationMoveCommandService(
            mapState,
            clock);

        var normal = service.MoveForward(searching: false);
        var searching = service.MoveForward(searching: true);

        Assert.True(normal.Moved);
        Assert.True(searching.Moved);
        Assert.Equal(1, clock[GameClockUnit.Minute]);
        Assert.Equal(1, clock[GameClockUnit.TenMinutes]);
    }

    [Fact]
    public void SearchToggleAndLookUseSourceFlagsAndEntryPoint()
    {
        var search = new ExplorationSearchState();
        var mapState = new ExplorationMapState(
            new GeoMap(
                new byte[256],
                new byte[256],
                new byte[256],
                new byte[256]),
            0,
            0,
            MapFacing.North);
        var clock = new GameClock();
        var service = new ExplorationMoveCommandService(
            mapState,
            clock,
            search);
        var script = new EclScript(
            [0x8010, 0x8020, 0x8030, 0x8040, 0x8050],
            new byte[0x100],
            20);

        Assert.True(service.ToggleSearch());
        var look = service.Look(script);

        // types.pas:454-461: searchLocation is the second ECL header entry.
        Assert.Equal(0x8020, look.EntryPoint);
        Assert.True(look.SearchActive);
        Assert.True(look.LookPending);
        Assert.Equal(3, search.Flags);
        Assert.Equal(1, clock[GameClockUnit.TenMinutes]);
        search.CompleteLook();
        Assert.Equal(1, search.Flags);
    }

    [Fact]
    public void SearchRunStartsSearchEntryAndClearsLookFlag()
    {
        var search = new ExplorationSearchState();
        search.BeginLook();
        var mapState = new ExplorationMapState(
            new GeoMap(
                new byte[256],
                new byte[256],
                new byte[256],
                new byte[256]),
            0,
            0,
            MapFacing.North);
        var service = new ExplorationMoveCommandService(
            mapState,
            new GameClock(),
            search);
        var script = new EclScript(
            [0x8010, 0x8020, 0x8030, 0x8040, 0x8050],
            new byte[0x100],
            20);

        var session = service.StartSearch(script);
        var result = service.CompleteSearch(
            new(0, true, []));

        // types.pas:454-461: searchLocation is the second ECL header entry.
        Assert.Equal(0x8020, session.State.InstructionPointer);
        Assert.True(result.Script.Stopped);
        Assert.False(result.LookPending);
    }

    [Fact]
    public void AutomapToggleHonorsLockedArea()
    {
        var service = new ExplorationMoveCommandService(
            new ExplorationMapState(
                new GeoMap(
                    new byte[256],
                    new byte[256],
                    new byte[256],
                    new byte[256]),
                0,
                0,
                MapFacing.North),
            new GameClock());

        var denied = service.ToggleAutomap(
            currentAutomap: false,
            areaLocked: true,
            "wrong",
            "key");
        var allowed = service.ToggleAutomap(
            currentAutomap: false,
            areaLocked: true,
            "key",
            "key");

        Assert.False(denied.Allowed);
        Assert.False(denied.AutomapEnabled);
        Assert.True(allowed.Allowed);
        Assert.True(allowed.AutomapEnabled);
    }

    [Fact]
    public void DoorServiceReturnsLockedDoorDecision()
    {
        var walls = new byte[GeoMapCodec.PlaneLength];
        walls[0] = 0x10;
        var barriers = new byte[GeoMapCodec.PlaneLength];
        barriers[0] = 2;
        var state = new ExplorationMapState(
            new GeoMap(
                walls,
                new byte[GeoMapCodec.PlaneLength],
                new byte[GeoMapCodec.PlaneLength],
                barriers),
            0,
            0,
            MapFacing.North);
        var service = new ExplorationDoorCommandService(
            new(new FixedRandom(1)),
            new(new FixedRandom(1)),
            new(),
            state);

        var decision = service.DecideMovement(
            new Party(),
            movementLock: 0,
            bashAllowed: true,
            pickAllowed: true,
            knockAllowed: true);

        Assert.Equal(
            MovementDisposition.LockedDoor,
            decision.Disposition);
        Assert.True(decision.DoorOptions?.Bash);
        Assert.False(decision.DoorOptions?.Pick);
        Assert.False(decision.DoorOptions?.Knock);
    }

    [Fact]
    public void TurnsRefreshWallAhead()
    {
        var northEast = new byte[256];
        var southWest = new byte[256];
        northEast[0] = 0xA3;
        southWest[0] = 0xC5;
        var state = new ExplorationMapState(
            new GeoMap(
                northEast,
                southWest,
                new byte[256],
                new byte[256]),
            0,
            0,
            MapFacing.North);

        Assert.Equal(MapFacing.West, state.TurnLeft());
        Assert.Equal(5, state.WallAhead);
        Assert.Equal(MapFacing.East, state.TurnAround());
        Assert.Equal(3, state.WallAhead);
        Assert.Equal(MapFacing.South, state.TurnRight());
        Assert.Equal(12, state.WallAhead);
    }

    private static byte[] CreateDaxArchive(byte id, byte[] payload)
    {
        var stored = new List<byte>();
        for (var offset = 0; offset < payload.Length;)
        {
            var count = Math.Min(127, payload.Length - offset);
            stored.Add((byte)(count - 1));
            stored.AddRange(payload.AsSpan(offset, count).ToArray());
            offset += count;
        }

        var data = new byte[11 + stored.Count];
        var writer = new LittleEndianWriter(data);
        writer.WriteUInt16(DaxArchiveCodec.EntrySize);
        writer.WriteByte(id);
        writer.WriteUInt32(0);
        writer.WriteUInt16(checked((ushort)payload.Length));
        writer.WriteUInt16(checked((ushort)stored.Count));
        stored.CopyTo(data, 11);
        return data;
    }

    private sealed class FixedRandom(int value) : IRandom
    {
        public int Next(
            int minimumInclusive,
            int maximumInclusive) =>
            Math.Clamp(value, minimumInclusive, maximumInclusive);
    }
}
