using ChampionsOfKrynn.Formats.Scripting;

namespace ChampionsOfKrynn.Formats.Tests;

public sealed class GbvmMemoryTests
{
    [Fact]
    public void WorldZonesRoundTripSourceBytes()
    {
        var zone0 = Enumerable.Range(
                0,
                2_048)
            .Select(index =>
                unchecked((byte)index))
            .ToArray();
        var zone1 = Enumerable.Range(
                0,
                2_048)
            .Select(index =>
                unchecked((byte)(index * 3)))
            .ToArray();
        var zone2 = Enumerable.Range(
                0,
                1_024)
            .Select(index =>
                unchecked((byte)(index + 7)))
            .ToArray();
        var memory = new GbvmMemory();

        memory.LoadWorldZones(
            zone0,
            zone1,
            zone2);

        Assert.Equal(zone0, memory.ReadZone0Bytes());
        Assert.Equal(zone1, memory.ReadZone1Bytes());
        Assert.Equal(zone2, memory.ReadZone2Bytes());
    }

    [Fact]
    public void WorldZonesAreViewsOverCallerStorage()
    {
        // types.pas:441-512 declares one copy of each zone, shared by the
        // scripts and the rest of the game; zone words are little-endian.
        var zone0 = new byte[2_048];
        var zone1 = new byte[2_048];
        var zone2 = new byte[1_024];
        var memory = new GbvmMemory(zone0, zone1, zone2);

        zone0[0x3F4] = 3;
        memory.WriteWord(GbvmMemory.Zone1Base + 1, 0x1234);
        memory.WriteWord(GbvmMemory.Zone2Top, 0xABCD);

        Assert.Equal(
            3,
            memory.ReadWord(GbvmMemory.Zone0Base + 0x3F4 / 2));
        Assert.Equal(0x34, zone1[2]);
        Assert.Equal(0x12, zone1[3]);
        Assert.Equal(0xCD, zone2[1_022]);
        Assert.Equal(0xAB, zone2[1_023]);
    }

    [Theory]
    [InlineData(2_047, 2_048, 1_024)]
    [InlineData(2_048, 2_049, 1_024)]
    [InlineData(2_048, 2_048, 1_022)]
    public void WorldZoneStorageMustMatchTheBankLength(
        int zone0Length,
        int zone1Length,
        int zone2Length)
    {
        Assert.Throws<ArgumentException>(() =>
            new GbvmMemory(
                new byte[zone0Length],
                new byte[zone1Length],
                new byte[zone2Length]));
    }

    [Fact]
    public void SharedMemorySurvivesNewEclSession()
    {
        var script = new EclScript(
            [0x8000, 0x8000, 0x8000, 0x8000, 0x8000],
            new byte[1],
            0);
        var memory = new GbvmMemory();
        memory.WriteWord(0x4B20, 0x1234);

        var session = new EclSession(
            script,
            EclEntryPoint.InitialEntry,
            memory);

        Assert.Same(memory, session.Memory);
        Assert.Equal(
            0x1234,
            session.Memory.ReadWord(0x4B20));
    }

    [Fact]
    public void RoutesAndRoundTripsWordBanks()
    {
        var memory = new GbvmMemory();

        memory.WriteWord(GbvmMemory.Zone0Base, 0x1234);
        memory.WriteWord(GbvmMemory.Zone1Top, 0x5678);
        memory.WriteWord(GbvmMemory.Zone2Base, 0x9ABC);

        Assert.Equal(0x1234, memory.ReadWord(GbvmMemory.Zone0Base));
        Assert.Equal(0x5678, memory.ReadWord(GbvmMemory.Zone1Top));
        Assert.Equal(0x9ABC, memory.ReadWord(GbvmMemory.Zone2Base));
    }

    [Fact]
    public void ScriptBankIsByteBounded()
    {
        // eclmenu.pas:673 stores the word in zone 3's byte array
        // (types.pas:568) with range checks off (TPC.CFG /$R-), keeping
        // the low byte.
        var memory = new GbvmMemory();

        memory.WriteWord(GbvmMemory.Zone3Base, 0x7F);
        Assert.Equal(0x7F, memory.ReadByte(GbvmMemory.Zone3Base));
        memory.WriteWord(GbvmMemory.Zone3Base, 0x1234);
        Assert.Equal(0x34, memory.ReadByte(GbvmMemory.Zone3Base));
    }

    [Fact]
    public void RejectsInvalidAndOverlappingLookalikeAddresses()
    {
        // eclmenu.pas:GbvmZone, lines 445-452, and c_gbvm.pas:8-15:
        // $4B00..$4EFF, $7C00..$7FFF, $7A00..$7BFF and $8000..$9DFF are
        // zones 0..3; any other address is zone 4.
        var memory = new GbvmMemory();

        Assert.Equal(GbvmBank.Invalid, GbvmMemory.GetBank(0x4AFF));
        Assert.Equal(GbvmBank.Invalid, GbvmMemory.GetBank(0x9E00));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => memory.ReadWord(0x4AFF));
    }

    [Fact]
    public void RunStateMaintainsReturnStack()
    {
        var state = new EclRunState(0x8000);
        state.PushReturn(0x8123);

        Assert.Equal(1, state.ReturnDepth);
        Assert.Equal(0x8123, state.PopReturn());
        Assert.Equal(0x8123, state.InstructionPointer);
    }

    [Fact]
    public void WritesZeroTerminatedStringAcrossWordCells()
    {
        var memory = new GbvmMemory();

        memory.WriteString(0x4B00, "OK");

        Assert.Equal('O', memory.ReadWord(0x4B00));
        Assert.Equal('K', memory.ReadWord(0x4B01));
        Assert.Equal(0, memory.ReadWord(0x4B02));
    }

    [Fact]
    public void StringWriteDoesNotCrossMemoryBank()
    {
        var memory = new GbvmMemory();
        memory.WriteWord(GbvmMemory.Zone0Top, 0x1234);

        Assert.Throws<ArgumentOutOfRangeException>(
            () => memory.WriteString(GbvmMemory.Zone0Top, "A"));
        Assert.Equal(0x1234, memory.ReadWord(GbvmMemory.Zone0Top));
    }

    [Fact]
    public void StringWriteRejectsNonByteCharacters()
    {
        var memory = new GbvmMemory();

        Assert.Throws<ArgumentException>(
            () => memory.WriteString(0x4B00, "\u0100"));
        Assert.Equal(0, memory.ReadWord(0x4B00));
    }

    [Fact]
    public void MapRegistersReadAndWriteThePartyPosition()
    {
        // eclmenu.pas:WriteGbvm, lines 687-695, and ReadGbvm, lines
        // 767-775: $C04B..$C04F are mapState x, y, facing, wallAhead and
        // event.
        var map = new GbvmMapRegisters { WallAhead = 3, Event = 9 };
        var memory = new GbvmMemory { MapWindow = map };

        memory.WriteWord(0xC04B, 12);
        memory.WriteWord(0xC04C, 7);

        Assert.Equal(12, map.X);
        Assert.Equal(7, map.Y);
        Assert.Equal(12, memory.ReadWord(0xC04B));
        Assert.Equal(7, memory.ReadWord(0xC04C));
        Assert.Equal(3, memory.ReadWord(0xC04E));
        Assert.Equal(9, memory.ReadWord(0xC04F));
    }

    [Theory]
    // eclmenu.pas:697-712: 4 is taken away until 0..3 remain, which name
    // North, East, South and West (c_dir.pas:8-14: 0, 2, 4, 6).
    [InlineData(0, 0)]
    [InlineData(1, 2)]
    [InlineData(3, 6)]
    [InlineData(5, 2)]
    [InlineData(0xFFFF, 6)]
    public void FacingWriteKeepsTheFourWayDirection(
        ushort value,
        byte facing)
    {
        var map = new GbvmMapRegisters();
        var memory = new GbvmMemory { MapWindow = map };

        memory.WriteWord(0xC04D, value);

        Assert.Equal(facing, map.Facing);
    }

    [Fact]
    public void FacingReadHalvesInTheThreeDimensionalView()
    {
        // eclmenu.pas:769-773: with VIEW_3D ($4BE6, c_gbvm.pas:21) zero the
        // facing reads as stored, else divided by 2. $4BEA (lines 741-742)
        // and $033D (line 760) always read it as stored.
        var memory = new GbvmMemory
        {
            MapWindow = new GbvmMapRegisters { Facing = 6 },
        };

        Assert.Equal(6, memory.ReadWord(0xC04D));
        memory.WriteWord(0x4BE6, 1);
        Assert.Equal(3, memory.ReadWord(0xC04D));
        Assert.Equal(6, memory.ReadWord(0x4BEA));
        Assert.Equal(6, memory.ReadWord(0x033D));
    }

    [Fact]
    public void PositionIsAShortIntThatSignExtends()
    {
        // eclmenu.pas:689 stores the word in a ShortInt (types.pas:600),
        // and line 767 sign-extends it back to a word.
        var map = new GbvmMapRegisters();
        var memory = new GbvmMemory { MapWindow = map };

        memory.WriteWord(0xC04B, 0x01FF);

        Assert.Equal(-1, map.X);
        Assert.Equal(0xFFFF, memory.ReadWord(0xC04B));
    }

    [Fact]
    public void ReadRegistersAreNeverWritten()
    {
        // eclmenu.pas:677-679 ignore writes to $FB, $FC and $B1, and
        // lines 757-759 read readRegister1..3, which nothing writes
        // (gdvars.pas:643-647). $35F (line 762) and $C059 (line 777) have
        // empty read branches.
        var memory = new GbvmMemory();

        foreach (var address in new ushort[] { 0x00FB, 0x00FC, 0x00B1 })
        {
            memory.WriteWord(address, 55);
            Assert.Equal(0, memory.ReadWord(address));
        }

        memory.WriteWord(0xC059, 4);
        Assert.Equal(0, memory.ReadWord(0xC059));
        Assert.Equal(0, memory.ReadWord(0x035F));
    }

    [Fact]
    public void WriteOnlyRegistersKeepTheirValues()
    {
        // eclmenu.pas:680 sets sndEffect; lines 714-722 set the floor and
        // horizon colour selections, keeping the low byte.
        var memory = new GbvmMemory();

        memory.WriteWord(0x03DE, 10);
        memory.WriteWord(0xC059, 0x0141);
        memory.WriteWord(0xC05F, 9);

        Assert.Equal(10, memory.SoundEffect);
        Assert.Equal(0x41, memory.FloorColorSelection);
        Assert.Equal(9, memory.HorizonColorSelection);
    }

    [Theory]
    // eclmenu.pas:675-725: writes to unnamed addresses outside the zones
    // (including $D022, line 724) are accepted and ignored.
    [InlineData(0xD022)]
    [InlineData(0x1234)]
    [InlineData(0xC050)]
    [InlineData(0x00B8)]
    public void UnnamedWritesOutsideTheZonesAreIgnored(ushort address)
    {
        var map = new GbvmMapRegisters();
        var memory = new GbvmMemory { MapWindow = map };

        memory.WriteWord(address, 3);

        Assert.Equal(0, map.X);
        Assert.Equal(0, memory.SoundEffect);
    }

    [Fact]
    public void RejectsUnmappedPseudoRegisters()
    {
        // eclmenu.pas:765-778 has no branch for $C050, so ReadGbvm returns
        // its uninitialized result; the port rejects the read (SOURCE
        // DEFECT in GbvmMemory.ReadOutsideZones).
        var memory = new GbvmMemory();

        Assert.Throws<ArgumentOutOfRangeException>(
            () => memory.ReadWord(0xC050));
    }

    [Fact]
    public void ZoneOneWordsReachTheAttachedCharacterWindow()
    {
        // eclmenu.pas:ReadGbvm, lines 745-749: a window word answers the
        // read; WriteGbvm, lines 666-669: the zone keeps the word and the
        // window applies it.
        var window = new RecordingWindow();
        var memory = new GbvmMemory
        {
            CharacterWindow = window,
        };

        memory.WriteWord(0x7CC3, 0x1234);
        memory.WriteWord(0x7C01, 0x0055);

        Assert.Equal(0x0BCD, memory.ReadWord(0x7CC3));
        Assert.Equal(0x0055, memory.ReadWord(0x7C01));
        Assert.Equal([(0xC3, 0x1234), (0x01, 0x0055)], window.Writes);
        memory.CharacterWindow = null;
        Assert.Equal(0x1234, memory.ReadWord(0x7CC3));
    }

    [Fact]
    public void OtherZonesNeverReachTheCharacterWindow()
    {
        var window = new RecordingWindow();
        var memory = new GbvmMemory
        {
            CharacterWindow = window,
        };

        memory.WriteWord(GbvmMemory.Zone0Base + 0xC3, 7);
        memory.WriteWord(GbvmMemory.Zone2Base + 0xC3, 8);

        Assert.Equal(7, memory.ReadWord(GbvmMemory.Zone0Base + 0xC3));
        Assert.Equal(8, memory.ReadWord(GbvmMemory.Zone2Base + 0xC3));
        Assert.Empty(window.Writes);
    }

    private sealed class RecordingWindow : IGbvmCharacterWindow
    {
        public List<(ushort Offset, ushort Value)> Writes { get; } = [];

        public bool TryRead(ushort offset, out ushort value)
        {
            value = 0x0BCD;
            return offset == 0xC3;
        }

        public void Write(ushort offset, ushort value) =>
            Writes.Add((offset, value));

        public bool TryRename(string name) => false;
    }

    // eclmenu.pas:WriteGbvm, lines 655-662.
    [Fact]
    public void AChangedView3DWordSwitchesTheInterface()
    {
        var window = new RecordingInterfaceWindow();
        var memory = new GbvmMemory { InterfaceWindow = window };

        memory.WriteWord(GbvmMemory.View3DAddress, 1);
        memory.WriteWord(GbvmMemory.View3DAddress, 0);

        Assert.Equal([true, false], window.Switches);
        Assert.Equal(0, memory.ReadWord(GbvmMemory.View3DAddress));
    }

    // eclmenu.pas:656: only a value that differs from the word switches.
    [Fact]
    public void WritingTheSameView3DValueDoesNotSwitch()
    {
        var window = new RecordingInterfaceWindow();
        var memory = new GbvmMemory { InterfaceWindow = window };

        memory.WriteWord(GbvmMemory.View3DAddress, 0);
        memory.WriteWord(GbvmMemory.View3DAddress, 2);
        memory.WriteWord(GbvmMemory.View3DAddress, 2);

        Assert.Equal([true], window.Switches);
    }

    // eclmenu.pas:659-662: any nonzero value is VIEW_3D, so a change from
    // one nonzero value to another still sets VIEW_3D.
    [Fact]
    public void ANonzeroToNonzeroChangeSwitchesTo3D()
    {
        var window = new RecordingInterfaceWindow();
        var memory = new GbvmMemory { InterfaceWindow = window };
        memory.WriteWord(GbvmMemory.View3DAddress, 1);

        memory.WriteWord(GbvmMemory.View3DAddress, 5);

        Assert.Equal([true, true], window.Switches);
    }

    [Fact]
    public void OtherZone0WordsDoNotSwitch()
    {
        var window = new RecordingInterfaceWindow();
        var memory = new GbvmMemory { InterfaceWindow = window };

        memory.WriteWord(0x4BE5, 1);
        memory.WriteWord(0x4BE7, 1);

        Assert.Empty(window.Switches);
    }

    private sealed class RecordingInterfaceWindow : IGbvmInterfaceWindow
    {
        public List<bool> Switches { get; } = [];

        public void View3DChanged(bool view3D) =>
            Switches.Add(view3D);
    }
}
