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
            [0x2D] = 1, [0x32] = 1, [0x34] = 1, [0x36] = 1,
            [0x38] = 1, [0x39] = 1, [0x3C] = 1, [0x3F] = 1,
            [0x40] = 1,
            [0x03] = 2, [0x08] = 2, [0x09] = 2, [0x0F] = 2,
            [0x10] = 2, [0x1F] = 2, [0x22] = 2, [0x41] = 2,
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
            if (operand.Kind != EclOperandKind.WordLiteral)
            {
                throw new InvalidDataException(
                    $"ECL entry point {index + 1} must be a literal word.");
            }

            entries[index] = operand.Value;
            ValidateAddress(entries[index], code.Length);
        }

        return new(entries, code, position);
    }

    public EclInstruction Decode(EclScript script, ushort address)
    {
        ArgumentNullException.ThrowIfNull(script);
        ValidateAddress(address, script.Code.Length);
        var code = script.Code.Span;
        var position = address - ZoneBase;
        var opcode = code[position++];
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
            EclOperandKind.InlineString or EclOperandKind.StringAddress =>
                throw new InvalidDataException(
                    $"ECL operand type 0x{(byte)kind:X2} requires variable string handling."),
            _ => throw new InvalidDataException(
                $"Unsupported ECL operand type 0x{(byte)kind:X2}."),
        };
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
