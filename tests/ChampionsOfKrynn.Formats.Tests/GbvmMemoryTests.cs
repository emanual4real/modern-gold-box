using ChampionsOfKrynn.Formats.Scripting;

namespace ChampionsOfKrynn.Formats.Tests;

public sealed class GbvmMemoryTests
{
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
}
