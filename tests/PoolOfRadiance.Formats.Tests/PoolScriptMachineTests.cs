using ModernGoldBox.Core;
using ModernGoldBox.Formats;
using PoolOfRadiance.Formats.Scripting;

namespace PoolOfRadiance.Formats.Tests;

public sealed class PoolScriptMachineTests
{
    private const ushort Out = 0x4C40;
    private const ushort Main = 0x9914;

    // OVL07.PAS:134-180: the header's five addresses, in order, and the words a new script resets.
    [Fact]
    public void ALoadedScriptRunsFromItsEntryPointsWithItsOwnVariablesCleared()
    {
        var machine = new PoolScriptMachine(new Highest());
        machine.Memory[0x4A00] = 7;
        machine.Memory[0x6E82] = 7;
        machine.Memory[0x4A20] = 7;
        machine.Load(Block([.. Save(1, Out), 0x00]));

        machine.Run(PoolScriptEntry.Initial);

        Assert.Equal(
            [1, 0, 0, 7, 0xFF, 1],
            new[] { Out, (ushort)0x4A00, (ushort)0x6E82, (ushort)0x4A20, (ushort)0x6DE1, (ushort)0x49E6 }.Select(a => (int)machine.Memory[a]));
    }

    [Fact]
    public void ALoadedGameKeepsTheScriptVariables()
    {
        var machine = new PoolScriptMachine(new Highest());
        machine.Memory[0x4A00] = 7;

        machine.Load(Block([0x00]), keepVariables: true);

        Assert.Equal(7, machine.Memory[0x4A00]);
    }

    // OVL03.PAS:ReturnCommand (657-670).
    [Fact]
    public void AReturnWithNoCallGoesOnWithTheNextCommand()
    {
        var machine = Run([0x13, .. Save(1, Out), 0x00]);

        Assert.Equal(1, machine.Memory[Out]);
    }

    // OVL03.PAS:ArithmeticCommand (312-336): a word answer, and no remainder is kept.
    [Fact]
    public void AnAnswerIsAWord()
    {
        var machine = Run([0x07, .. Word(300), .. Byte(3), .. At(Out), 0x00]);

        Assert.Equal(900, machine.Memory[Out]);
    }

    // OVL07.PAS:ReadVmWord (597-638): the party's place, the facing as a quarter turn.
    [Fact]
    public void AScriptReadsAndMovesTheParty()
    {
        var machine = new PoolScriptMachine(new Highest());
        machine.Memory.Column = 3;
        machine.Memory.Facing = MapFacing.South;
        machine.Load(Block(
        [
            0x09, .. At(0xC04B), .. At(Out),
            0x09, .. At(0xC04D), .. At(Out + 1),
            0x09, .. Byte(12), .. At(0xC04C),
            0x09, .. Byte(5), .. At(0xC04D),
            0x00,
        ]));

        machine.Run(PoolScriptEntry.Step);

        Assert.Equal((3, 2), (machine.Memory[Out], machine.Memory[Out + 1]));
        Assert.Equal((12, MapFacing.East, true), (machine.Memory.Row, machine.Memory.Facing, machine.Memory.PartyMoved));
    }

    // OVL07.PAS:ReadVmString and WriteVmString (641-780): a character in each word, up to a 0.
    [Fact]
    public void AStringIsStoredOneCharacterToAWordAndCompared()
    {
        // "AB" packed: two 6-bit codes, 1 and 2.
        byte[] text = [0x80, 2, 0x04, 0x20];
        var machine = Run(
        [
            0x09, .. text, .. At(Out),
            0x03, .. StringAt(Out), .. text,
            0x16, .. Save(1, Out + 8),
            0x00,
        ]);

        Assert.Equal(('A', 'B', 0, 1), ((char)machine.Memory[Out], (char)machine.Memory[Out + 1],
            (int)machine.Memory[Out + 2], (int)machine.Memory[Out + 8]));
    }

    // OVL07.PAS:SkipCommand (1033-1057): command 54 is skipped with one operand, so its second is run as commands.
    [Fact]
    public void ASkippedCommandIsReadPastAsTheOriginalDoes()
    {
        // Skipped: command 54 and one operand. What is left, 00 00, ends the script.
        var machine = Run([0x03, .. Byte(1), .. Byte(2), 0x16, 54, .. Byte(1), .. Byte(1), .. Save(1, Out), 0x00]);

        Assert.Equal(0, machine.Memory[Out]);
    }

    [Fact]
    public void ACommandThatIsNotImplementedStopsTheScript() =>
        Assert.Throws<NotSupportedException>(() => Run([0x1D, 0x00]));

    private static PoolScriptMachine Run(byte[] code)
    {
        var machine = new PoolScriptMachine(new Highest());
        machine.Load(Block(code));
        machine.Run(PoolScriptEntry.Step);
        return machine;
    }

    // A two-byte prefix, five header entries of a filler byte and a word operand, then the code, which every entry runs.
    private static byte[] Block(byte[] code)
    {
        byte[] entry = [0, .. Word(Main)];
        return [0, 0, .. entry, .. entry, .. entry, .. entry, .. entry, .. code];
    }

    private static byte[] Byte(byte value) => [0, value];

    private static byte[] At(int address) => [1, (byte)address, (byte)(address >> 8)];

    private static byte[] Word(int value) => [2, (byte)value, (byte)(value >> 8)];

    private static byte[] StringAt(int address) => [0x81, (byte)address, (byte)(address >> 8)];

    private static byte[] Save(byte value, int address) => [0x09, .. Byte(value), .. At(address)];

    private sealed class Highest : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) => maximumInclusive;
    }
}
