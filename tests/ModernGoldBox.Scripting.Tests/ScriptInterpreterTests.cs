using ModernGoldBox.Core;
using ModernGoldBox.Formats;

namespace ModernGoldBox.Scripting.Tests;

public sealed class ScriptInterpreterTests
{
    private const ushort Start = 0x8000;
    private const ushort Out = 0x4C40;

    // PoR OVL03.PAS:ArithmeticCommand and DKK eclvm.pas:280-300: subtraction takes the first operand from the second.
    [Theory]
    [InlineData(0x04, 3, 10, 13)]
    [InlineData(0x05, 3, 10, 7)]
    [InlineData(0x06, 17, 5, 3)]
    [InlineData(0x07, 6, 7, 42)]
    public void ArithmeticStoresTheAnswer(byte command, byte first, byte second, int expected)
    {
        var script = Run([command, .. Byte(first), .. Byte(second), .. At(Out), 0x00]);

        Assert.Equal(expected, script.Memory.Values[Out]);
    }

    // DKK eclvm.pas:280-300 keeps the remainder of a division; PoR keeps none.
    [Theory]
    [InlineData(0x7F3F, 2)]
    [InlineData(null, 0)]
    public void ADivisionLeavesItsRemainderWhereTheGameSays(int? address, int expected)
    {
        var script = Run([0x06, .. Byte(17), .. Byte(5), .. At(Out), 0x00], (ushort?)address);

        Assert.Equal(expected, script.Memory.Values.GetValueOrDefault((ushort)0x7F3F));
    }

    // PoR OVL03.PAS:CompareCommand and RunIfCompared: =, <>, <, >, <=, >= of the first operand against the second.
    [Theory]
    [InlineData(0x16, false)]
    [InlineData(0x17, true)]
    [InlineData(0x18, true)]
    [InlineData(0x19, false)]
    [InlineData(0x1A, true)]
    [InlineData(0x1B, false)]
    public void AConditionRunsOrSkipsTheNextCommand(byte condition, bool runs)
    {
        var script = Run([0x03, .. Byte(1), .. Byte(2), condition, .. Save(1, Out), 0x00]);

        Assert.Equal(runs, script.Memory.Values.ContainsKey(Out));
    }

    // PoR OVL03.PAS:CompareBothPairsCommand and DKK eclvm.pas:589-613.
    [Theory]
    [InlineData(2, true)]
    [InlineData(3, false)]
    public void ComparingBothPairsIsEqualOnlyWhenBothAre(byte last, bool matched)
    {
        var script = Run([0x14, .. Byte(1), .. Byte(1), .. Byte(2), .. Byte(last), 0x16, .. Save(1, Out), 0x00]);

        Assert.Equal(matched, script.Memory.Values.ContainsKey(Out));
    }

    // PoR OVL03.PAS:GosubCommand and ReturnCommand.
    [Fact]
    public void AGosubReturnsToTheCommandAfterIt()
    {
        // The subroutine at $800C: after the four bytes of the call, the save and the exit.
        var script = Run([0x02, .. Word(0x800B), .. Save(1, Out), 0x00, .. Save(2, Out + 1), 0x13]);

        Assert.Equal((1, 2), (script.Memory.Values[Out], script.Memory.Values[Out + 1]));
    }

    // PoR OVL03.PAS:SelectCaseCommand: the choice counts from 0, and one past the list goes on with the next command.
    [Theory]
    [InlineData(0x25, 0, 1)]
    [InlineData(0x25, 1, 2)]
    [InlineData(0x25, 2, 3)]
    [InlineData(0x26, 1, 2)]
    public void ASelectionPicksItsTarget(byte command, byte choice, int expected)
    {
        // The command takes 11 bytes and each target 7.
        var script = Run(
        [
            command, .. Byte(choice), .. Byte(2), .. Word(0x8012), .. Word(0x8019),
            .. Save(3, Out), 0x00,
            .. Save(1, Out), 0x00,
            .. Save(2, Out), 0x00,
        ]);

        Assert.Equal(expected, script.Memory.Values[Out]);
    }

    // PoR OVL03.PAS:CopyIndexedWordCommand and StoreIndexedWordCommand.
    [Fact]
    public void ATableIsWrittenAndReadByIndex()
    {
        var script = Run(
        [
            0x35, .. Byte(9), .. Word(Out), .. Byte(3),
            0x2A, .. Word(Out), .. Byte(3), .. At(Out + 8),
            0x00,
        ]);

        Assert.Equal((9, 9), (script.Memory.Values[Out + 3], script.Memory.Values[Out + 8]));
    }

    // PoR OVL03.PAS:BitwiseCommand: the result is stored and compared, as 0 against it.
    [Theory]
    [InlineData(0x2F, 4)]
    [InlineData(0x30, 7)]
    public void AndAndOrStoreTheirResult(byte command, int expected)
    {
        var script = Run([command, .. Byte(5), .. Byte(6), .. At(Out), 0x18, .. Save(1, Out + 1), 0x00]);

        Assert.Equal(expected, script.Memory.Values[Out]);
        Assert.Equal(1, script.Memory.Values[Out + 1]);
    }

    // PoR OVL03.PAS:RandomCommand: 0 to the operand, and 255 is not raised.
    [Theory]
    [InlineData(5, 5)]
    [InlineData(255, 254)]
    public void ARandomNumberRunsFromZeroToTheOperand(byte range, int greatest)
    {
        var script = Run([0x08, .. Byte(range), .. At(Out), 0x00]);

        Assert.Equal(greatest, script.Memory.Values[Out]);
    }

    // PoR OVL03.PAS:GotoCommand and EndCommand: the end forgets the calls and no later command runs.
    [Fact]
    public void AGotoJumpsAndTheEndStopsTheRun()
    {
        var script = Run([0x01, .. Word(0x8006), 0x00, 0x00, .. Save(1, Out), 0x00, .. Save(2, Out)]);

        Assert.Equal(1, script.Memory.Values[Out]);
    }

    // A command the shared machine does not know is the game's to run.
    [Fact]
    public void AnotherCommandIsLeftToTheGame()
    {
        var script = Run([0x1D, 0x00]);

        Assert.Equal([0x1D], script.Left);
    }

    private static byte[] Byte(byte value) => [0, value];

    private static byte[] At(int address) => [1, (byte)address, (byte)(address >> 8)];

    private static byte[] Word(int value) => [2, (byte)value, (byte)(value >> 8)];

    private static byte[] Save(byte value, int address) => [0x09, .. Byte(value), .. At(address)];

    private static TestScript Run(byte[] code, ushort? remainder = null)
    {
        var script = new TestScript(new Memory(), remainder);
        script.Run(code);
        return script;
    }

    private static EclOpcodeLayout Layout()
    {
        var table = new Dictionary<byte, EclOperandLayout>();
        foreach (var (operands, opcodes) in new (int, byte[])[]
        {
            (1, [0x01, 0x02]), (2, [0x03, 0x08, 0x09]), (3, [0x04, 0x05, 0x06, 0x07, 0x2A, 0x2F, 0x30, 0x35]), (4, [0x14]),
        })
        {
            foreach (var opcode in opcodes)
            {
                table.Add(opcode, new(operands));
            }
        }
        table.Add(0x25, new(2, HasList: true));
        table.Add(0x26, new(2, HasList: true));
        return new(table);
    }

    private sealed class Memory : IScriptMemory
    {
        public Dictionary<ushort, int> Values { get; } = [];

        public ushort Read(ushort address, EclOperandKind kind) => (ushort)Values.GetValueOrDefault(address);

        public void Write(ushort address, ushort value, EclOperandKind kind) => Values[address] = value;

        public string ReadString(ushort address) => string.Empty;

        public void WriteString(ushort address, string text)
        {
        }
    }

    private sealed class Highest : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) => maximumInclusive;
    }

    private sealed class TestScript(Memory memory, ushort? remainder)
        : ScriptInterpreter(memory, Layout(), Layout(), new Highest())
    {
        public Memory Memory { get; } = memory;

        public List<byte> Left { get; } = [];

        protected override ushort? DivisionRemainderAddress => remainder;

        public void Run(byte[] code)
        {
            Begin(new([Start], code, 0));
            Next = EntryPoint(0);
            while (!Stopped)
            {
                var instruction = Fetch();
                LoadOperandStrings(instruction);
                if (!TryExecuteShared(instruction))
                {
                    Left.Add(instruction.Opcode);
                }
            }
        }
    }
}
