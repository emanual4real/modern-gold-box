using ChampionsOfKrynn.Formats.Scripting;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Formats.Tests;

public sealed class EclVirtualMachineTests
{
    [Fact]
    public void ResolvesLiteralsAndGbvmAddresses()
    {
        var session = CreateSession([]);
        session.Memory.WriteWord(0x4B00, 42);
        var machine = new EclVirtualMachine(new FixedRandom(1));

        Assert.Equal(
            7,
            machine.ResolveOperand(
                session,
                new(EclOperandKind.ByteLiteral, 7)));
        Assert.Equal(
            42,
            machine.ResolveOperand(
                session,
                new(EclOperandKind.WordAddress, 0x4B00)));
    }

    [Fact]
    public void SaveAndArithmeticWriteResolvedValues()
    {
        var session = CreateSession(
        [
            0x09, 0, 7, 2, 0x00, 0x4B,
            0x04, 0, 4, 0, 5, 2, 0x00, 0x4B,
        ]);
        var machine = new EclVirtualMachine(new FixedRandom(1));

        var saved = machine.Execute(session);
        var arithmetic = machine.Execute(session);

        Assert.Equal((ushort)7, saved.WrittenValue);
        Assert.Equal((ushort)9, arithmetic.WrittenValue);
        Assert.Equal(9, session.Memory.ReadWord(0x4B00));
    }

    [Fact]
    public void DivisionStoresRemainder()
    {
        var session = CreateSession(
        [
            0x06, 0, 7, 0, 2, 2, 0x00, 0x4B,
        ]);
        var machine = new EclVirtualMachine(new FixedRandom(1));

        var result = machine.Execute(session);

        Assert.Equal((ushort)3, result.WrittenValue);
        Assert.Equal(1, machine.DivisionRemainder);
    }

    [Fact]
    public void GosubAndReturnRestoreInstructionPointer()
    {
        var code = new byte[16];
        new byte[] { 0x02, 2, 0x20, 0x80, 0x00 }.CopyTo(code, 0);
        code[12] = 0x13;
        var session = CreateSession(code);
        var machine = new EclVirtualMachine(new FixedRandom(1));

        machine.Execute(session);
        Assert.Equal(0x8020, session.State.InstructionPointer);
        var returned = machine.Execute(session);

        Assert.Equal(0x8018, session.State.InstructionPointer);
        Assert.False(returned.Stopped);
    }

    [Fact]
    public void CompareSetsSixRelationalFlags()
    {
        var session = CreateSession(
        [
            0x03, 0, 4, 0, 9,
        ]);
        var machine = new EclVirtualMachine(new FixedRandom(1));

        machine.Execute(session);

        Assert.False(machine.ComparisonFlags[0]);
        Assert.True(machine.ComparisonFlags[1]);
        Assert.True(machine.ComparisonFlags[2]);
        Assert.True(machine.ComparisonFlags[4]);
        Assert.False(machine.ComparisonFlags[3]);
        Assert.False(machine.ComparisonFlags[5]);
    }

    [Fact]
    public void RandomWritesInclusiveZeroBasedRoll()
    {
        var session = CreateSession(
        [
            0x08, 0, 3, 2, 0x00, 0x4B,
        ]);
        var machine = new EclVirtualMachine(new FixedRandom(3));

        var result = machine.Execute(session);

        Assert.Equal((ushort)3, result.WrittenValue);
    }

    [Fact]
    public void UnsupportedOpcodeFailsExplicitly()
    {
        var session = CreateSession([0x10, 0, 0]);

        Assert.Throws<NotSupportedException>(
            () => new EclVirtualMachine(new FixedRandom(1)).Execute(session));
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

    private sealed class FixedRandom(int value) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(value, minimumInclusive, maximumInclusive);
    }
}
