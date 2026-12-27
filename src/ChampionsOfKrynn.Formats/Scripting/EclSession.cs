namespace ChampionsOfKrynn.Formats.Scripting;

public sealed class EclSession
{
    private readonly EclScriptCodec codec = new(KrynnEclOpcodes.Layout);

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
        LoadStrings(instruction);
        return instruction;
    }

    /// <summary>The number of GDVars.gbStrings entries (gdvars.pas:681).</summary>
    public const int StringSlotCount = 20;

    private readonly string[] gbStrings =
        Enumerable.Repeat(string.Empty, StringSlotCount).ToArray();

    /// <summary>
    /// GDVars.gbStrings (gdvars.pas:681), index 0 for entry 1: the strings
    /// the last commands' arguments decoded, kept from command to command.
    /// Each LoadEclVars call (eclmenu.pas, lines 206-241) puts its string
    /// arguments into entries 1, 2, 3... in order and leaves the rest as
    /// they were. Starts empty, as the source's zeroed global.
    /// </summary>
    public IReadOnlyList<string> StringSlots => gbStrings;

    /// <summary>Sets gbStrings entry <paramref name="slot"/> (from 1).</summary>
    public void SetStringSlot(int slot, string text)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(slot, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(slot, StringSlotCount);
        ArgumentNullException.ThrowIfNull(text);
        gbStrings[slot - 1] = text;
    }

    // The command's LoadEclVars calls: VERTICAL MENU loads 3 arguments,
    // then its options (eclvm.pas, lines 620 and 625); HORIZONTAL MENU 2,
    // then its options (lines 665 and 669); ON GOTO and ON GOSUB 2, then
    // their targets (lines 1021 and 1025). Each call numbers its strings
    // from entry 1 again. Every other command with arguments loads them in
    // one call.
    private void LoadStrings(EclInstruction instruction)
    {
        var first = instruction.Opcode switch
        {
            0x15 => 3,
            0x2B or 0x25 or 0x26 => 2,
            _ => instruction.Operands.Count,
        };
        first = Math.Min(first, instruction.Operands.Count);
        LoadStrings(instruction.Operands.Take(first).Select(StringOf));
        LoadStrings(instruction.Operands.Skip(first).Select(StringOf));
    }

    private string? StringOf(EclOperand operand) =>
        operand.Kind switch
        {
            EclOperandKind.InlineString => operand.Text ?? string.Empty,
            EclOperandKind.StringAddress => Memory.ReadString(operand.Value),
            _ => null,
        };

    // One LoadEclVars call: each string argument (types $80 and $81) takes
    // the next entry from 1 (eclmenu.pas, lines 223-237).
    private void LoadStrings(IEnumerable<string?> arguments)
    {
        var slot = 0;
        foreach (var text in arguments)
        {
            if (text is null)
            {
                continue;
            }
            slot++;
            // SOURCE DEFECT: eclmenu.pas, lines 224 and 233 count past
            // entry 20 for a command with more than 20 string arguments (a
            // VERTICAL or HORIZONTAL MENU of more options) and write past
            // the array, over whatever follows it in memory. C# cannot write
            // past an array, so the port drops those strings.
            if (slot <= StringSlotCount)
            {
                gbStrings[slot - 1] = text;
            }
        }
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
    // varTypes/varLo/varHi; the port keeps no such shared operand state.
    // Their strings do take gbStrings entries (StringSlots).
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
        var strings = new List<string?>(operandCount);
        for (var index = 0; index < operandCount; index++)
        {
            var kind = Memory.ReadByte(ScriptAddress(position + 1));
            var low = Memory.ReadByte(ScriptAddress(position + 2));
            position += 2;
            if (kind is 1 or 2 or 3)
            {
                position++;
                strings.Add(null);
            }
            else if (kind == 0x81)
            {
                position++;
                var high = Memory.ReadByte(ScriptAddress(position));
                // DerefGbString (eclmenu.pas, lines 878-913).
                strings.Add(Memory.ReadString((ushort)(low | high << 8)));
            }
            else if (kind == 0x80)
            {
                // ConvGbString (eclmenu.pas:827-875) reads one byte for
                // each of the string's low-byte length.
                var encoded = new byte[low];
                for (var offset = 0; offset < low; offset++)
                {
                    encoded[offset] = Memory.ReadByte(
                        ScriptAddress(position + 1 + offset));
                }
                position += low;
                strings.Add(EclScriptCodec.DecodeInlineString(encoded));
            }
            else
            {
                strings.Add(null);
            }
        }
        // The skipped arguments still go through LoadEclVars, so their
        // strings take gbStrings entries (eclmenu.pas, lines 1079-1095).
        LoadStrings(strings);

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
