using System.Text;

using ModernGoldBox.Formats;

namespace ChampionsOfKrynn.Formats.Scripting;

public sealed class EclScriptCodec
{
    public const ushort ZoneBase = 0x8000;
    public const int MaximumCodeLength = 7_680;

    private static readonly IReadOnlyDictionary<byte, int> OperandCounts =
        new Dictionary<byte, int>
        {
            [0x01] = 1, [0x02] = 1, [0x0A] = 1, [0x0E] = 1,
            [0x11] = 1, [0x12] = 1, [0x1D] = 1, [0x20] = 1,
            [0x2D] = 1, [0x32] = 1,
            // PROTECTION ($3C) is absent: eclvm.pas:EclProtection (lines
            // 1828-1831) reads no operands.
            [0x38] = 1, [0x39] = 1, [0x3F] = 1,
            [0x40] = 1,
            [0x03] = 2, [0x08] = 2, [0x09] = 2, [0x0F] = 2,
            [0x10] = 2, [0x1F] = 2, [0x22] = 2, [0x34] = 2,
            [0x36] = 2,
            [0x41] = 2,
            [0x04] = 3, [0x05] = 3, [0x06] = 3, [0x07] = 3,
            [0x0B] = 3, [0x0C] = 3, [0x21] = 3, [0x28] = 3,
            [0x2A] = 3, [0x2F] = 3, [0x30] = 3, [0x35] = 3,
            [0x37] = 3, [0x3B] = 3,
            [0x14] = 4, [0x23] = 4,
            [0x2E] = 5,
            [0x1E] = 6, [0x2C] = 6,
            [0x27] = 8,
            [0x29] = 14,
        };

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
        var position = address - ZoneBase;
        var opcode = code[position++];
        if (opcode is 0x25 or 0x26)
        {
            return DecodeComputedJump(
                code,
                address,
                opcode,
                ref position,
                resolveOperand);
        }

        if (opcode is 0x15 or 0x2B)
        {
            return DecodeVariableMenu(
                code,
                address,
                opcode,
                ref position,
                resolveOperand);
        }

        if (!OperandCounts.TryGetValue(opcode, out var operandCount))
        {
            return new(opcode, address, [], 1);
        }

        var start = address - ZoneBase;
        var operands = new List<EclOperand>(operandCount);
        for (var index = 0; index < operandCount; index++)
        {
            operands.Add(ReadOperand(code, ref position));
        }

        return new(opcode, address, operands, position - start);
    }

    private static EclInstruction DecodeVariableMenu(
        ReadOnlySpan<byte> code,
        ushort address,
        byte opcode,
        ref int position,
        Func<EclOperand, ushort>? resolveOperand)
    {
        var start = address - ZoneBase;
        var prefixCount = opcode == 0x15 ? 3 : 2;
        var countIndex = prefixCount - 1;
        var operands = new List<EclOperand>(prefixCount);
        for (var index = 0; index < prefixCount; index++)
        {
            operands.Add(ReadOperand(code, ref position));
        }

        var countOperand = operands[countIndex];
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
                $"ECL opcode 0x{opcode:X2} option count {countValue} exceeds 255.");
        }

        if (countValue == 0)
        {
            throw new InvalidDataException(
                $"ECL opcode 0x{opcode:X2} requires at least one menu option.");
        }

        for (var index = 0; index < countValue; index++)
        {
            operands.Add(ReadOperand(code, ref position));
        }

        return new(opcode, address, operands, position - start);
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

    private static EclInstruction DecodeComputedJump(
        ReadOnlySpan<byte> code,
        ushort address,
        byte opcode,
        ref int position,
        Func<EclOperand, ushort>? resolveOperand)
    {
        var start = address - ZoneBase;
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
    internal static string DecodeInlineString(ReadOnlySpan<byte> encoded)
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

    private static void ValidateAddress(ushort address, int codeLength)
    {
        var offset = address - ZoneBase;
        if (offset < 0 || offset >= codeLength)
        {
            throw new InvalidDataException(
                $"ECL address 0x{address:X4} lies outside the script code.");
        }
    }
}
