namespace ChampionsOfKrynn.Formats.Scripting;

public sealed class EclSession
{
    private readonly EclScriptCodec codec = new();

    public EclSession(
        EclScript script,
        EclEntryPoint entryPoint = EclEntryPoint.SearchLocation,
        GbvmMemory? memory = null)
    {
        Script = script ?? throw new ArgumentNullException(nameof(script));
        Memory = memory ?? new();
        Memory.LoadScript(script);
        State = new(script.EntryPoints[(int)entryPoint]);
    }

    public EclScript Script { get; }
    public GbvmMemory Memory { get; }
    public EclRunState State { get; }
    private EclTreasureResult? treasure;

    public EclInstruction Step()
    {
        var instruction = codec.Decode(
            Script,
            State.InstructionPointer,
            ResolveOperand);
        State.SetInstructionPointer(checked(
            (ushort)(State.InstructionPointer + instruction.Length)));
        return instruction;
    }

    /// <summary>
    /// Steps over the command at the instruction pointer without running it
    /// (eclmenu.pas:SkipEclCmd, lines 1075-1099), as a false IF does
    /// (eclvm.pas:EclIf, lines 462-470). The opcode's entry in the skip
    /// table, not its decoded instruction, says how many arguments are
    /// passed over, each measured as LoadEclVars reads it
    /// (eclmenu.pas:206-241).
    /// </summary>
    // SOURCE DEFECT: eclmenu.pas:1079 skips one argument for CLOCK ($34) and
    // ADD NPC ($36), whose commands read two (eclvm.pas:1595, 1656), and
    // the table has no entry for the variable-length VERTICAL MENU ($15),
    // ON GOTO/ON GOSUB ($25/$26) and HORIZONTAL MENU ($2B), which line 1097
    // steps over as a single byte. The script then runs the rest of the
    // skipped command's bytes as commands. No production script places
    // one of these opcodes after an IF.
    // PORT DEFECT: eclmenu.pas:215-237 also leaves the skipped arguments in
    // varTypes/varLo/varHi and decodes its strings into gbStrings; the
    // port keeps no such shared operand state.
    public void SkipCommand()
    {
        var position = (int)State.InstructionPointer;
        var operandCount = Memory.ReadByte(State.InstructionPointer) switch
        {
            0x01 or 0x02 or 0x0A or 0x0E or 0x11 or 0x12 or 0x1D or 0x20 or
            0x2D or 0x32 or 0x34 or 0x36 or 0x38 or 0x39 or 0x3C or 0x3F or
            0x40 => 1,
            0x03 or 0x08 or 0x09 or 0x0F or 0x10 or 0x1F or 0x22 or
            0x41 => 2,
            >= 0x04 and <= 0x07 or 0x0B or 0x0C or 0x21 or 0x28 or 0x2A or
            0x2F or 0x30 or 0x35 or 0x37 or 0x3B => 3,
            0x14 or 0x23 => 4,
            0x2E => 5,
            0x1E or 0x2C => 6,
            0x27 => 8,
            0x29 => 14,
            _ => 0,
        };
        for (var index = 0; index < operandCount; index++)
        {
            var kind = Memory.ReadByte(ScriptAddress(position + 1));
            var low = Memory.ReadByte(ScriptAddress(position + 2));
            position += 2;
            if (kind is 1 or 2 or 3 or 0x81)
            {
                position++;
            }
            else if (kind == 0x80)
            {
                // ConvGbString (eclmenu.pas:827-875) reads one byte for
                // each of the string's low-byte length.
                position += low;
            }
        }

        // eclmenu.pas:240 (LoadEclVars) and 1097 both end one byte on.
        State.SetInstructionPointer(ScriptAddress(position + 1));
    }

    // SOURCE DEFECT: eclmenu.pas:215-234 reads zone3^ with range checks
    // off (TPC.CFG /$R-), so a skip that runs past $9DFF reads beyond the
    // zone. C# cannot read outside the array; the address is rejected.
    private static ushort ScriptAddress(int address) =>
        address is >= GbvmMemory.Zone3Base and <= GbvmMemory.Zone3Top
            ? (ushort)address
            : throw new InvalidDataException(
                $"ECL skip ran past the script zone at 0x{address:X}.");

    public void SetTreasure(
        EclTreasureResult result) =>
        treasure = result ??
            throw new ArgumentNullException(nameof(result));

    public EclTreasureResult? ConsumeTreasure()
    {
        var consumed = treasure;
        treasure = null;
        return consumed;
    }

    private ushort ResolveOperand(EclOperand operand)
    {
        return operand.Kind switch
        {
            EclOperandKind.ByteLiteral or EclOperandKind.WordLiteral =>
                operand.Value,
            EclOperandKind.WordAddress or EclOperandKind.ByteAddress =>
                Memory.ReadWord(operand.Value),
            _ => throw new NotSupportedException(
                $"ECL operand kind 0x{(byte)operand.Kind:X2} is not resolved numerically."),
        };
    }
}
