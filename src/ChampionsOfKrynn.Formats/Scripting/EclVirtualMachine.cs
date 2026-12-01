using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Formats.Scripting;

public sealed class EclVirtualMachine
{
    private readonly bool[] comparison = new bool[6];
    private readonly IRandom random;

    public EclVirtualMachine(IRandom random)
    {
        this.random = random ?? throw new ArgumentNullException(nameof(random));
    }

    public IReadOnlyList<bool> ComparisonFlags => comparison;
    public ushort DivisionRemainder { get; private set; }

    public EclExecutionResult Execute(EclSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (session.State.Stopped)
        {
            throw new InvalidOperationException("The ECL session is stopped.");
        }

        var instruction = session.Step();
        return instruction.Opcode switch
        {
            0x00 => Exit(session, instruction),
            0x01 => Jump(session, instruction),
            0x02 => Gosub(session, instruction),
            0x03 => Compare(instruction, session),
            0x04 => Arithmetic(instruction, session, 0x04),
            0x05 => Arithmetic(instruction, session, 0x05),
            0x06 => Arithmetic(instruction, session, 0x06),
            0x07 => Arithmetic(instruction, session, 0x07),
            0x08 => Random(instruction, session),
            0x09 => Save(instruction, session),
            0x13 => Return(session, instruction),
            0x14 => CompareAnd(instruction, session),
            0x16 => Conditional(session, instruction, 0),
            0x17 => Conditional(session, instruction, 1),
            0x18 => Conditional(session, instruction, 2),
            0x19 => Conditional(session, instruction, 3),
            0x1A => Conditional(session, instruction, 4),
            0x1B => Conditional(session, instruction, 5),
            _ => throw new NotSupportedException(
                $"ECL opcode 0x{instruction.Opcode:X2} is not implemented."),
        };
    }

    public ushort ResolveOperand(
        EclSession session,
        EclOperand operand)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(operand);
        return operand.Kind switch
        {
            EclOperandKind.ByteLiteral or EclOperandKind.WordLiteral =>
                operand.Value,
            EclOperandKind.WordAddress or EclOperandKind.ByteAddress =>
                session.Memory.ReadWord(operand.Value),
            _ => throw new NotSupportedException(
                $"ECL operand kind 0x{(byte)operand.Kind:X2} is not resolved numerically."),
        };
    }

    private EclExecutionResult Exit(
        EclSession session,
        EclInstruction instruction)
    {
        session.State.Stop();
        session.State.ClearReturnStack();
        return new(instruction, true);
    }

    private EclExecutionResult Jump(
        EclSession session,
        EclInstruction instruction)
    {
        session.State.SetInstructionPointer(RequireWord(instruction, 0));
        return new(instruction, false);
    }

    private EclExecutionResult Gosub(
        EclSession session,
        EclInstruction instruction)
    {
        session.State.PushReturn(session.State.InstructionPointer);
        session.State.SetInstructionPointer(RequireWord(instruction, 0));
        return new(instruction, false);
    }

    private static EclExecutionResult Return(
        EclSession session,
        EclInstruction instruction)
    {
        if (session.State.ReturnDepth == 0)
        {
            session.State.Stop();
        }
        else
        {
            session.State.PopReturn();
        }

        return new(instruction, session.State.Stopped);
    }

    private EclExecutionResult Compare(
        EclInstruction instruction,
        EclSession session)
    {
        RequireCount(instruction, 2);
        SetComparison(
            ResolveOperand(session, instruction.Operands[0]),
            ResolveOperand(session, instruction.Operands[1]));
        return new(instruction, false);
    }

    private EclExecutionResult CompareAnd(
        EclInstruction instruction,
        EclSession session)
    {
        RequireCount(instruction, 4);
        var equal =
            ResolveOperand(session, instruction.Operands[0]) ==
            ResolveOperand(session, instruction.Operands[1]) &&
            ResolveOperand(session, instruction.Operands[2]) ==
            ResolveOperand(session, instruction.Operands[3]);
        Array.Fill(comparison, false);
        comparison[equal ? 0 : 1] = true;
        return new(instruction, false);
    }

    private EclExecutionResult Arithmetic(
        EclInstruction instruction,
        EclSession session,
        byte opcode)
    {
        RequireCount(instruction, 3);
        var left = ResolveOperand(session, instruction.Operands[0]);
        var right = ResolveOperand(session, instruction.Operands[1]);
        var address = RequireWord(instruction, 2);
        ushort result;
        if (opcode == 0x06)
        {
            if (right == 0)
            {
                throw new DivideByZeroException("ECL division by zero.");
            }

            result = checked((ushort)(left / right));
            DivisionRemainder = checked((ushort)(left % right));
        }
        else
        {
            result = opcode switch
            {
                0x04 => checked((ushort)(left + right)),
                0x05 => checked((ushort)(right - left)),
                0x07 => checked((ushort)(left * right)),
                _ => throw new InvalidOperationException(),
            };
        }

        session.Memory.WriteWord(address, result);
        return new(instruction, false, true, address, result);
    }

    private EclExecutionResult Random(
        EclInstruction instruction,
        EclSession session)
    {
        RequireCount(instruction, 2);
        var maximum = ResolveOperand(session, instruction.Operands[0]);
        var upper = maximum < 255 ? maximum : 254;
        var value = checked((ushort)random.Next(0, upper));
        var address = RequireWord(instruction, 1);
        session.Memory.WriteWord(address, value);
        return new(instruction, false, true, address, value);
    }

    private EclExecutionResult Save(
        EclInstruction instruction,
        EclSession session)
    {
        RequireCount(instruction, 2);
        var value = ResolveOperand(session, instruction.Operands[0]);
        var address = RequireWord(instruction, 1);
        session.Memory.WriteWord(address, value);
        return new(instruction, false, true, address, value);
    }

    private EclExecutionResult Conditional(
        EclSession session,
        EclInstruction instruction,
        int comparisonIndex)
    {
        if (!comparison[comparisonIndex])
        {
            var skipped = session.Step();
            if (skipped.Opcode is not 0x00)
            {
                return new(instruction, false);
            }
        }

        return new(instruction, false);
    }

    private void SetComparison(int left, int right)
    {
        comparison[0] = left == right;
        comparison[1] = left != right;
        comparison[2] = left < right;
        comparison[3] = left > right;
        comparison[4] = left <= right;
        comparison[5] = left >= right;
    }

    private static ushort RequireWord(
        EclInstruction instruction,
        int index)
    {
        RequireCount(instruction, index + 1);
        return instruction.Operands[index].Kind switch
        {
            EclOperandKind.WordLiteral or EclOperandKind.WordAddress =>
                instruction.Operands[index].Value,
            _ => throw new InvalidDataException(
                $"ECL operand {index + 1} is not a word address/value."),
        };
    }

    private static void RequireCount(
        EclInstruction instruction,
        int count)
    {
        if (instruction.Operands.Count != count)
        {
            throw new InvalidDataException(
                $"ECL opcode 0x{instruction.Opcode:X2} requires {count} operands.");
        }
    }
}
