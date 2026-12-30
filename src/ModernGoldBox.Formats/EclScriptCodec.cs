using System.Text;

namespace ModernGoldBox.Formats;

public sealed class EclScriptCodec
{
    public const ushort ZoneBase = 0x8000;
    public const int MaximumCodeLength = 7_680;

    private readonly EclOpcodeLayout opcodes;

    /// <param name="codeBase">The script address of the first code byte: <see cref="ZoneBase"/> for the Krynn games,
    /// $9900 for Pool of Radiance.</param>
    public EclScriptCodec(EclOpcodeLayout opcodes, ushort codeBase = ZoneBase)
    {
        this.opcodes = opcodes ?? throw new ArgumentNullException(nameof(opcodes));
        CodeBase = codeBase;
    }

    public ushort CodeBase { get; }

    public EclScript Read(ReadOnlySpan<byte> daxPayload)
    {
        if (daxPayload.Length < 2)
        {
            throw new EndOfStreamException("An ECL DAX payload requires a two-byte prefix.");
        }

        var codeLength = daxPayload.Length - 2;
        if (codeLength is < 0 or > MaximumCodeLength)
        {
            throw new InvalidDataException(
                $"ECL script length must be at most {MaximumCodeLength} bytes.");
        }

        var code = daxPayload[2..].ToArray();
        var position = 0;
        var entries = new ushort[5];
        for (var index = 0; index < entries.Length; index++)
        {
            var operand = ReadHeaderOperand(code, ref position);
            if (operand.Kind is not
                (EclOperandKind.WordAddress or
                 EclOperandKind.WordLiteral or
                 EclOperandKind.ByteAddress))
            {
                throw new InvalidDataException(
                    $"ECL entry point {index + 1} must be a word-sized numeric operand.");
            }

            entries[index] = operand.Value;
            ValidateAddress(entries[index], code.Length);
        }

        return new(entries, code, position);
    }

    public EclInstruction Decode(EclScript script, ushort address) =>
        Decode(script, address, null);

    public EclInstruction Decode(
        EclScript script,
        ushort address,
        Func<EclOperand, ushort>? resolveOperand)
    {
        ArgumentNullException.ThrowIfNull(script);
        ValidateAddress(address, script.Code.Length);
        var code = script.Code.Span;
        var position = address - CodeBase;
        var opcode = code[position++];
        var layout = opcodes[opcode];
        var start = address - CodeBase;
        var operands = new List<EclOperand>(layout.Fixed);
        for (var index = 0; index < layout.Fixed; index++)
        {
            operands.Add(ReadOperand(code, ref position));
        }

        if (layout.HasList)
        {
            var count = ListCount(opcode, operands[^1], layout.ListRequired, resolveOperand);
            for (var index = 0; index < count; index++)
            {
                operands.Add(ReadOperand(code, ref position));
            }
        }

        return new(opcode, address, operands, position - start);
    }

    private static int ListCount(
        byte opcode,
        EclOperand countOperand,
        bool required,
        Func<EclOperand, ushort>? resolveOperand)
    {
        var count = countOperand.Kind switch
        {
            EclOperandKind.ByteLiteral or EclOperandKind.WordLiteral =>
                countOperand.Value,
            EclOperandKind.WordAddress or EclOperandKind.ByteAddress
                when resolveOperand is not null =>
                resolveOperand(countOperand),
            _ => throw new InvalidDataException(
                $"ECL opcode 0x{opcode:X2} requires a numeric literal or resolvable count operand."),
        };
        if (count > byte.MaxValue)
        {
            throw new InvalidDataException(
                $"ECL opcode 0x{opcode:X2} list count {count} exceeds 255.");
        }

        if (count == 0 && required)
        {
            throw new InvalidDataException(
                $"ECL opcode 0x{opcode:X2} requires at least one menu option.");
        }

        return count;
    }

    // eclmenu.pas:ConvGbString, lines 863-873, drops zero characters and
    // DecodeGameCharacter (lines 434-440) adds 64 below 32. The string is
    // a gbStrings entry (gdvars.pas:681, String[255]), so Concat keeps at
    // most 255 characters of the up to 340 that 255 bytes hold.
    private static void AppendGameCharacter(
        StringBuilder text,
        int value)
    {
        if (value != 0 && text.Length < byte.MaxValue)
        {
            text.Append((char)(value > 31 ? value : value + 64));
        }
    }

    private EclInstruction DecodeComputedJump(
        ReadOnlySpan<byte> code,
        ushort address,
        byte opcode,
        ref int position,
        Func<EclOperand, ushort>? resolveOperand)
    {
        var start = address - CodeBase;
        var selector = ReadOperand(code, ref position);
        var countOperand = ReadOperand(code, ref position);
        var countValue = countOperand.Kind switch
        {
            EclOperandKind.ByteLiteral or EclOperandKind.WordLiteral =>
                countOperand.Value,
            EclOperandKind.WordAddress or EclOperandKind.ByteAddress
                when resolveOperand is not null =>
                resolveOperand(countOperand),
            _ => throw new InvalidDataException(
                $"ECL opcode 0x{opcode:X2} requires a numeric literal or resolvable count operand."),
        };
        if (countValue > byte.MaxValue)
        {
            throw new InvalidDataException(
                $"ECL opcode 0x{opcode:X2} target count {countValue} exceeds 255.");
        }

        var count = (byte)countValue;
        var operands = new List<EclOperand>(count + 2) { selector, countOperand };
        for (var index = 0; index < count; index++)
        {
            operands.Add(ReadOperand(code, ref position));
        }

        return new(opcode, address, operands, position - start);
    }

    private static EclOperand ReadOperand(
        ReadOnlySpan<byte> code,
        ref int position)
    {
        var kind = (EclOperandKind)ReadRequired(code, ref position);
        var low = ReadRequired(code, ref position);
        return kind switch
        {
            EclOperandKind.ByteLiteral => new(kind, low),
            EclOperandKind.WordAddress or
            EclOperandKind.WordLiteral or
            EclOperandKind.ByteAddress =>
                new(kind, (ushort)(low | ReadRequired(code, ref position) << 8)),
            EclOperandKind.InlineString => ReadInlineString(code, ref position, low),
            EclOperandKind.StringAddress =>
                new(kind, (ushort)(low | ReadRequired(code, ref position) << 8)),
            // PORT DEFECT: eclmenu.pas:LoadEclVars, lines 215-238, reads
            // only the type and low byte of any other type and goes on;
            // the codec rejects it. No production script uses one.
            _ => throw new InvalidDataException(
                $"Unsupported ECL operand type 0x{(byte)kind:X2}."),
        };
    }

    /// <summary>
    /// The text of an inline string's encoded bytes (ConvGbString,
    /// eclmenu.pas:827-875).
    /// </summary>
    public static string DecodeInlineString(ReadOnlySpan<byte> encoded)
    {
        var position = 0;
        return ReadInlineString(encoded, ref position, encoded.Length).Text ??
            string.Empty;
    }

    private static EclOperand ReadInlineString(
        ReadOnlySpan<byte> code,
        ref int position,
        int byteCount)
    {
        const int maximumByteCount = byte.MaxValue;
        if (byteCount > maximumByteCount)
        {
            throw new InvalidDataException("ECL inline string is too long.");
        }

        if (byteCount > code.Length - position)
        {
            throw new EndOfStreamException(
                $"ECL input ended inside an inline string at script offset 0x{position:X}.");
        }

        var encoded = code.Slice(position, byteCount);
        position += byteCount;
        var decoded = new StringBuilder((byteCount * 4 + 2) / 3);
        for (var offset = 0; offset < encoded.Length; offset += 3)
        {
            var first = encoded[offset];
            AppendGameCharacter(decoded, first >> 2);
            if (offset + 1 >= encoded.Length)
            {
                break;
            }

            var second = encoded[offset + 1];
            AppendGameCharacter(
                decoded,
                ((first & 0x03) << 4) | (second >> 4));
            if (offset + 2 >= encoded.Length)
            {
                break;
            }

            var third = encoded[offset + 2];
            AppendGameCharacter(
                decoded,
                ((second & 0x0F) << 2) | (third >> 6));
            AppendGameCharacter(decoded, third & 0x3F);
        }

        return new(EclOperandKind.InlineString, 0, decoded.ToString());
    }

    private static EclOperand ReadHeaderOperand(
        ReadOnlySpan<byte> code,
        ref int position)
    {
        _ = ReadRequired(code, ref position);
        return ReadOperand(code, ref position);
    }

    private static byte ReadRequired(ReadOnlySpan<byte> data, ref int position)
    {
        if ((uint)position >= (uint)data.Length)
        {
            throw new EndOfStreamException(
                $"ECL input ended at script offset 0x{position:X}.");
        }

        return data[position++];
    }

    private void ValidateAddress(ushort address, int codeLength)
    {
        var offset = address - CodeBase;
        if (offset < 0 || offset >= codeLength)
        {
            throw new InvalidDataException(
                $"ECL address 0x{address:X4} lies outside the script code.");
        }
    }
}
