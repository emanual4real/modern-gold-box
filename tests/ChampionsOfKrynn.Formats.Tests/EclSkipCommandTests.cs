using ChampionsOfKrynn.Formats.Scripting;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Formats.Tests;

/// <summary>
/// IF ($16..$1B, eclvm.pas:EclIf, lines 460-471) and the command skip it
/// uses (eclmenu.pas:SkipEclCmd, lines 1075-1099, measuring arguments as
/// LoadEclVars does, lines 206-241).
/// </summary>
public sealed class EclSkipCommandTests
{
    // COMPARE 1, 2 (eclvm.pas:EclCompare, lines 94-111) clears "equal" and
    // sets "not equal"; IF = at $8019 then skips the command at $801A.
    private static readonly byte[] CompareUnequalThenIfEqual =
    [
        0x03, 0, 1, 0, 2,
        0x16,
    ];

    private const ushort SkippedCommand = 0x801A;

    [Theory]
    // Line 1081: one argument; a byte literal (type 0) is two bytes, and
    // line 240 ends one byte on.
    [InlineData(new byte[] { 0x0A, 0, 9 }, 3)]
    // Lines 219-222: types 1, 2 and 3 add a high byte (GOTO $801E).
    [InlineData(new byte[] { 0x01, 2, 0x1E, 0x80 }, 4)]
    // Lines 223-230 and ConvGbString (lines 827-875): an inline string
    // passes over as many bytes as its low byte.
    [InlineData(new byte[] { 0x11, 0x80, 3, 0x41, 0x42, 0x43 }, 6)]
    // Lines 231-237: a string address adds a high byte.
    [InlineData(new byte[] { 0x12, 0x81, 0x00, 0x4B }, 4)]
    // Lines 218-238 have no branch for another type: type and low byte
    // only.
    [InlineData(new byte[] { 0x0A, 5, 9 }, 3)]
    // Line 1083: two arguments.
    [InlineData(new byte[] { 0x03, 0, 1, 1, 0x00, 0x4B }, 6)]
    // Line 1095: fourteen arguments.
    [InlineData(new byte[]
    {
        0x29,
        0, 1, 0, 2, 0, 3, 0, 4, 0, 5, 0, 6, 0, 7,
        0, 8, 0, 9, 0, 10, 0, 11, 0, 12, 0, 13, 0, 14,
    }, 29)]
    // Line 1097: an opcode without arguments is one byte.
    [InlineData(new byte[] { 0x0D }, 1)]
    public void FalseIfSkipsTheCommandAsLoadEclVarsMeasuresIt(
        byte[] skipped,
        int length)
    {
        var session = CreateSession([.. CompareUnequalThenIfEqual, .. skipped]);
        var machine = new EclVirtualMachine(new FixedRandom());

        machine.Execute(session);
        machine.Execute(session);

        Assert.Equal(
            (ushort)(SkippedCommand + length),
            session.State.InstructionPointer);
    }

    [Theory]
    // SOURCE DEFECT: eclmenu.pas:1079 lists CLOCK ($34) and ADD NPC ($36)
    // with one argument, though eclvm.pas:1595 and 1656 read two; the
    // second argument's type byte (0, EXIT) is the next command.
    [InlineData(0x34)]
    [InlineData(0x36)]
    public void FalseIfSkipsOnlyOneArgumentOfClockAndAddNpc(byte opcode)
    {
        var session = CreateSession(
            [.. CompareUnequalThenIfEqual, opcode, 0, 5, 0, 1]);
        var machine = new EclVirtualMachine(new FixedRandom());

        machine.Execute(session);
        machine.Execute(session);

        Assert.Equal(0x801D, session.State.InstructionPointer);
        Assert.Equal(0x00, machine.Execute(session).Instruction.Opcode);
        Assert.True(session.State.Stopped);
    }

    [Theory]
    // SOURCE DEFECT: eclmenu.pas:1078-1098 has no entry for VERTICAL MENU,
    // ON GOTO, ON GOSUB or HORIZONTAL MENU; line 1097 steps over the
    // opcode byte alone.
    [InlineData(0x15)]
    [InlineData(0x25)]
    [InlineData(0x26)]
    [InlineData(0x2B)]
    public void FalseIfStepsOverTheOpcodeByteOfVariableLengthCommands(
        byte opcode)
    {
        var session = CreateSession(
            [.. CompareUnequalThenIfEqual, opcode, 0, 1, 0, 1]);
        var machine = new EclVirtualMachine(new FixedRandom());

        machine.Execute(session);
        machine.Execute(session);

        Assert.Equal(0x801B, session.State.InstructionPointer);
    }

    [Theory]
    // eclvm.pas:464-469: each IF tests its own flag; COMPARE 1, 2 sets
    // "not equal", "less" and "less or equal" (eclmenu.pas:EclCompareInt,
    // lines 1000, 1001 and 1003), so those IFs run the next command.
    [InlineData(0x17)]
    [InlineData(0x18)]
    [InlineData(0x1A)]
    public void TrueIfRunsTheNextCommand(byte ifOpcode)
    {
        var session = CreateSession(
            [0x03, 0, 1, 0, 2, ifOpcode, 0x34, 0, 5, 0, 1]);
        var machine = new EclVirtualMachine(new FixedRandom());

        machine.Execute(session);
        machine.Execute(session);

        Assert.Equal(SkippedCommand, session.State.InstructionPointer);
    }

    [Fact]
    public void SkipReadsTheZeroFilledZoneAfterTheScript()
    {
        // LoadEclScript (eclmenu.pas:317) zero-fills zone 3 before copying
        // the script; a skip whose string runs past the script reads those
        // zero bytes.
        var session = CreateSession([.. CompareUnequalThenIfEqual, 0x11, 0x80, 40]);
        var machine = new EclVirtualMachine(new FixedRandom());

        machine.Execute(session);
        machine.Execute(session);

        Assert.Equal(SkippedCommand + 43, session.State.InstructionPointer);
    }

    private static EclSession CreateSession(byte[] instructions)
    {
        const int headerLength = 20;
        var code = new byte[Math.Max(0x30, headerLength + instructions.Length)];
        Array.Copy(instructions, 0, code, headerLength, instructions.Length);
        return new EclSession(
            new EclScript(
                [0x8014, 0x8014, 0x8014, 0x8014, 0x8014],
                code,
                headerLength));
    }

    private sealed class FixedRandom(int value = 1) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(value, minimumInclusive, maximumInclusive);
    }
}
