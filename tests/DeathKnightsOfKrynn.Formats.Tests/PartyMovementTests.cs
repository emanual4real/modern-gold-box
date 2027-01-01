using ModernGoldBox.Import;
using DeathKnightsOfKrynn.Formats.Import;
using DeathKnightsOfKrynn.Formats.Scripting;
using ModernGoldBox.Core;
using ModernGoldBox.Formats;

namespace DeathKnightsOfKrynn.Formats.Tests;

public sealed class PartyMovementTests
{
    private const ushort Hours = 0x4BC9;
    private const ushort Minutes = 0x4BC7;
    private const ushort TenMinutes = 0x4BC8;

    // explore.pas:MapMainMenu lines 98-113: Left and Right turn a quarter,
    // Down turns about, and each looks up the wall ahead.
    [Theory]
    [InlineData(MapFacing.North, MapFacing.West, MapFacing.East, MapFacing.South)]
    [InlineData(MapFacing.West, MapFacing.South, MapFacing.North, MapFacing.East)]
    public void TurnsAreQuartersAndAboutFace(MapFacing from, MapFacing left, MapFacing right, MapFacing around)
    {
        var (machine, party) = Start(new MapBuilder().Wall(5, 5, MapFacing.West, 3));
        machine.Memory.X = 5;
        machine.Memory.Y = 5;

        machine.Memory.Facing = from;
        party.TurnLeft();
        Assert.Equal(left, machine.Memory.Facing);
        Assert.Equal(left == MapFacing.West ? 3 : 0, machine.Memory.WallAhead);

        machine.Memory.Facing = from;
        party.TurnRight();
        Assert.Equal(right, machine.Memory.Facing);

        machine.Memory.Facing = from;
        party.TurnAround();
        Assert.Equal(around, machine.Memory.Facing);
    }

    private const ushort InDungeon = 0x4BE6;

    // explore.pas:MovePartyWilderness lines 66-81: a step in the facing (the eight directions), the old cell remembered, twelve hours.
    [Fact]
    public void AnOverlandStepMovesTheMarkerAndTakesTwelveHours()
    {
        var (machine, party) = Start(new MapBuilder());
        machine.Memory[InDungeon] = 0;
        machine.Memory[PartyMovement.WildXAddress] = 5;
        machine.Memory[PartyMovement.WildYAddress] = 5;
        party.FaceOverland(1);

        _ = party.StepWithScripts().ToArray();

        Assert.True(party.Overland);
        Assert.Equal((6, 4), (machine.Memory[PartyMovement.WildXAddress], machine.Memory[PartyMovement.WildYAddress]));
        Assert.Equal((5, 5), (machine.Memory[PartyMovement.PreviousXAddress], machine.Memory[PartyMovement.PreviousYAddress]));
        Assert.Equal(12, machine.Memory[Hours]);
    }

    // explore.pas:75-76: columns 0..37 and rows 0..14.
    [Theory]
    [InlineData(37, 7, 2, 37, 7)]
    [InlineData(0, 7, 6, 0, 7)]
    [InlineData(10, 14, 4, 10, 14)]
    [InlineData(10, 0, 0, 10, 0)]
    public void AnOverlandStepStaysOnTheMap(int x, int y, int facing, int expectedX, int expectedY)
    {
        var (machine, party) = Start(new MapBuilder());
        machine.Memory[InDungeon] = 0;
        machine.Memory[PartyMovement.WildXAddress] = (byte)x;
        machine.Memory[PartyMovement.WildYAddress] = (byte)y;
        party.FaceOverland(facing);

        _ = party.StepWithScripts().ToArray();

        Assert.Equal((expectedX, expectedY), (machine.Memory[PartyMovement.WildXAddress], machine.Memory[PartyMovement.WildYAddress]));
    }

    // explore.pas:119-122: the Search word flips the searching bit.
    [Fact]
    public void SearchFlipsTheSearchingBit()
    {
        var (_, party) = Start(new MapBuilder());

        party.ToggleSearch();
        Assert.True(party.Searching);
        party.ToggleSearch();
        Assert.False(party.Searching);
    }

    // explore.pas:123-128 and eclvm.pas:1821-1830: Look takes a turn (ten minutes) and runs the after-move script with the search flags 1;
    // afterwards only the searching bit that was there is left.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LookTakesATurnAndRestoresTheSearchingBit(bool searching)
    {
        var (machine, party) = Start(new MapBuilder());
        if (searching)
        {
            party.ToggleSearch();
        }

        party.BeginLook();
        Assert.Equal(1, machine.Memory[TenMinutes]);
        Assert.Equal(searching ? 3 : 2, machine.Memory[PartyMovement.SearchFlagsAddress]);
        _ = machine.Look().ToArray();

        Assert.Equal(searching ? 1 : 0, machine.Memory[PartyMovement.SearchFlagsAddress]);
    }

    // explore.pas:ResolveMovement lines 217-239, MovePartyForward3D 47-62.
    [Fact]
    public void AStepMovesAndLooksAtTheNewCell()
    {
        var (machine, party) = Start(new MapBuilder().Event(6, 5, 0x83).Wall(6, 5, MapFacing.East, 2));
        machine.Memory.X = 5;
        machine.Memory.Y = 5;
        machine.Memory.Facing = MapFacing.East;

        Assert.True(party.StepForward());

        Assert.Equal((6, 5), (machine.Memory.X, machine.Memory.Y));
        Assert.Equal(0x83, machine.Memory.Event);
        Assert.Equal(2, machine.Memory.WallAhead);
        Assert.Equal(1, machine.Memory[Minutes]);
    }

    // view3d.pas:GetBarrierType lines 187-207: a wall with barrier bits 0 or 2 stops
    // the party (ResolveMovement steps only for 1).
    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void ABarrierStopsTheParty(int bits)
    {
        var (machine, party) = Start(new MapBuilder().Wall(5, 5, MapFacing.North, 1).Barrier(5, 5, MapFacing.North, bits));
        machine.Memory.X = 5;
        machine.Memory.Y = 5;
        machine.Memory.Facing = MapFacing.North;

        Assert.False(party.StepForward());

        Assert.Equal((5, 5), (machine.Memory.X, machine.Memory.Y));
        Assert.Equal(0, machine.Memory[Minutes]);
    }

    // explore.pas:MoveForward lines 33-39 and MovePartyForward3D 51-54: leaving
    // the 16x16 map sets the leave-map flag and the step wraps.
    [Fact]
    public void StepsOffTheEdgeSetTheFlagAndWrap()
    {
        var (machine, party) = Start(new MapBuilder());
        machine.Memory.X = 15;
        machine.Memory.Y = 3;
        machine.Memory.Facing = MapFacing.East;

        Assert.True(party.StepForward());

        Assert.Equal((0, 3), (machine.Memory.X, machine.Memory.Y));
        Assert.Equal(1, machine.Memory[PartyMovement.LeaveMapAddress]);
    }

    // explore.pas:ResolveMovement lines 222-232: movement 255 is suppressed once.
    [Fact]
    public void SuppressedMovementIsClearedInstead()
    {
        var (machine, party) = Start(new MapBuilder());
        machine.Memory[PartyMovement.MoveLockedAddress] = 255;

        Assert.False(party.StepForward());

        Assert.Equal(0, machine.Memory[PartyMovement.MoveLockedAddress]);
    }

    // explore.pas:57-58: ten minutes while searching.
    [Fact]
    public void SearchingTakesTenMinutes()
    {
        var (machine, party) = Start(new MapBuilder());
        machine.Memory[PartyMovement.SearchFlagsAddress] = 1;

        party.StepForward();

        Assert.Equal(1, machine.Memory[TenMinutes]);
        Assert.Equal(0, machine.Memory[Minutes]);
    }

    // gametime.pas:ValidateClock lines 148-153 and ClockDisplay 28-57: a new day
    // steps each moon's counter.
    [Fact]
    public void ANewDayStepsTheMoons()
    {
        var (machine, party) = Start(new MapBuilder());
        machine.Memory[Hours] = 23;
        machine.Memory[TenMinutes] = 5;
        machine.Memory[Minutes] = 9;
        machine.Memory[0x4BC6] = 9;

        party.StepForward();

        Assert.Equal(0, machine.Memory[Hours]);
        Assert.Equal(1, machine.Memory[0x4BCA]);
        Assert.Equal([1, 1, 1], [machine.Memory[0x4CFC], machine.Memory[0x4CFD], machine.Memory[0x4CFE]]);
    }

    // gametime.pas:ValidateClock lines 154-162: the year reaching 256 ages each member (C3: one clock, GameTime's).
    [Fact]
    public void TheYearReaching256AgesThePartyAndTheZoneKeepsAByte()
    {
        var (machine, party) = Start(new MapBuilder());
        var member = new ChampionsCharacterImporter().ImportCharacter(ChampionsCharacterImporterTests.Source()).Character;
        machine.Party = [member];
        var age = member.Identity.Age;
        foreach (var (address, value) in new (ushort, byte)[] { (0x4BC6, 9), (Minutes, 9), (TenMinutes, 5), (Hours, 23), (0x4BCA, 29), (0x4BCB, 11), (0x4BCC, 255) })
        {
            machine.Memory[address] = value;
        }

        party.StepForward();

        Assert.Equal(age + 1, machine.Party[0].Identity.Age);
        Assert.Equal(0, machine.Memory[0x4BCC]);
    }

    // eclvm.pas:GameLoop, lines 1809-1830: the before-move script sees the party
    // where it stood, the after-move script where it arrived, and the previous
    // place is kept for it.
    [Fact]
    public void TheBeforeMoveScriptRunsBeforeTheStepAndTheAfterMoveScriptAfter()
    {
        byte[] before = [0x09, .. Operand(0xC04B), .. Operand(0x4C40), 0x00];
        byte[] after = [0x09, .. Operand(0xC04B), .. Operand(0x4C41), 0x00];
        var (machine, party) = Start(new MapBuilder(), before, after);
        machine.Memory.X = 5;
        machine.Memory.Y = 5;
        machine.Memory.Facing = MapFacing.East;

        _ = party.StepWithScripts().ToArray();

        Assert.Equal([5, 6], [machine.Memory[0x4C40], machine.Memory[0x4C41]]);
        Assert.Equal(5, machine.Memory[0x4BF0]);
        Assert.Equal(6, machine.Memory.X);
    }

    // The area map (user, 2027-01-01): a step marks the arrival, and through a secret door reveals both its sides. Map 99's wall
    // type 4 is a plain wall.
    [Fact]
    public void WalkingThroughASecretDoorRevealsBothItsSides()
    {
        var map = new MapBuilder()
            .Wall(5, 5, MapFacing.East, 4).Barrier(5, 5, MapFacing.East, 1)
            .Wall(6, 5, MapFacing.West, 4).Barrier(6, 5, MapFacing.West, 1);
        var (machine, party) = Start(map);
        machine.Memory[ScriptMachine.GeoMapAddress] = 99;
        machine.Memory.X = 5;
        machine.Memory.Y = 5;
        machine.Memory.Facing = MapFacing.East;

        _ = party.StepWithScripts().ToArray();

        Assert.True(machine.Explored.Contains(99, 5, 5));
        Assert.True(machine.Explored.Contains(99, 6, 5));
        Assert.True(machine.Explored.IsDoorRevealed(99, 5, 5, MapFacing.East));
        Assert.True(machine.Explored.IsDoorRevealed(99, 6, 5, MapFacing.West));
    }

    private static byte[] Operand(int address) => [1, (byte)address, (byte)(address >> 8)];

    private static (ScriptMachine Machine, PartyMovement Party) Start(
        MapBuilder builder,
        byte[]? beforeMove = null,
        byte[]? afterMove = null)
    {
        // A script that is in a dungeon and loads a map: LOAD FILES (eclvm.pas:652-656).
        byte[] code =
        [
            0x09, 0, 1, 1, 0xE6, 0x4B,
            0x21, 0, 5, 0, 255, 0, 255,
            0x00,
        ];
        var machine = new ScriptMachine(
            _ => Script(code, beforeMove ?? [0x00], afterMove ?? [0x00]),
            _ => builder.Build(),
            new Fixed());
        _ = machine.StartNewGame().ToArray();
        return (machine, new PartyMovement(machine));
    }

    // gameinit.pas:ResetGameState (236-262): the variables are cleared and the party stands at 7,13 facing east.
    [Fact]
    public void ResettingTheGameClearsTheVariablesAndThePosition()
    {
        var (machine, _) = Start(new MapBuilder());
        machine.Memory[0x4C00] = 5;
        machine.Memory.X = 3;

        machine.ResetGameState();

        Assert.Equal(0, machine.Memory[0x4C00]);
        Assert.Equal((7, 13, MapFacing.East), (machine.Memory.X, machine.Memory.Y, machine.Memory.Facing));
    }

    // A block: a two-byte prefix, five header entries, the code, then two empty entries.
    private static byte[] Script(byte[] main, byte[] beforeMove, byte[] afterMove)
    {
        const int header = 20;
        var mainAt = (ushort)(0x8000 + header);
        var beforeAt = (ushort)(mainAt + main.Length + 1);
        var afterAt = (ushort)(beforeAt + beforeMove.Length);
        byte[] Entry(ushort address) => [0, 2, (byte)address, (byte)(address >> 8)];
        return
        [
            0, 0,
            .. Entry(beforeAt), .. Entry(afterAt), .. Entry(mainAt), .. Entry(mainAt), .. Entry(mainAt),
            .. main, 0x00, .. beforeMove, .. afterMove,
        ];
    }

    private sealed class MapBuilder
    {
        private readonly byte[] northEast = new byte[256];
        private readonly byte[] southWest = new byte[256];
        private readonly byte[] events = new byte[256];
        private readonly byte[] barriers = new byte[256];

        public MapBuilder Wall(int x, int y, MapFacing side, int type)
        {
            var offset = y * 16 + x;
            switch (side)
            {
                case MapFacing.North: northEast[offset] = (byte)(northEast[offset] & 0x0F | type << 4); break;
                case MapFacing.East: northEast[offset] = (byte)(northEast[offset] & 0xF0 | type); break;
                case MapFacing.South: southWest[offset] = (byte)(southWest[offset] & 0x0F | type << 4); break;
                default: southWest[offset] = (byte)(southWest[offset] & 0xF0 | type); break;
            }
            return this;
        }

        public MapBuilder Event(int x, int y, byte value)
        {
            events[y * 16 + x] = value;
            return this;
        }

        public MapBuilder Barrier(int x, int y, MapFacing side, int bits)
        {
            var shift = side switch { MapFacing.North => 0, MapFacing.East => 2, MapFacing.South => 4, _ => 6 };
            barriers[y * 16 + x] = (byte)(barriers[y * 16 + x] | bits << shift);
            return this;
        }

        public GeoMap Build() => new(northEast, southWest, events, barriers);
    }

    private sealed class Fixed : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) => minimumInclusive;
    }
}
