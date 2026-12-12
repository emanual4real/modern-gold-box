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
        var memory = new GbvmMemory();

        memory.WriteWord(GbvmMemory.Zone3Base, 0x7F);
        Assert.Equal(0x7F, memory.ReadByte(GbvmMemory.Zone3Base));
        Assert.Throws<OverflowException>(
            () => memory.WriteWord(GbvmMemory.Zone3Base, 0x100));
    }

    [Fact]
    public void RejectsInvalidAndOverlappingLookalikeAddresses()
    {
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
    public void SupportsSourceDefinedPseudoRegisters()
    {
        var memory = new GbvmMemory();

        Assert.Equal(0, memory.ReadWord(0xC04F));
        memory.WriteWord(0xC04B, 12);
        memory.WriteWord(0xC04D, 5);

        Assert.Equal(12, memory.ReadWord(0xC04B));
        Assert.Equal(1, memory.ReadWord(0xC04D));
    }

    [Fact]
    public void RejectsUnmappedPseudoRegisters()
    {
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
    }
}
