using ModernGoldBox.Core;
using ModernGoldBox.Core.Scripting;
using ModernGoldBox.Formats;

namespace ModernGoldBox.Scripting;

/// <summary>
/// The part of the script machine the games share (CoK and DKK eclvm.pas, PoR OVL03.PAS): where the script is, its calls, its
/// comparison flags and strings, and the commands that only move about the script or move data. A game derives from it and runs
/// every other command.
/// </summary>
/// <remarks>The command numbers are those of Death Knights of Krynn and Pool of Radiance, which agree on these commands.</remarks>
public abstract class ScriptInterpreter
{
    private readonly IScriptMemory memory;
    private readonly EclOpcodeLayout layout;
    private readonly EclScriptCodec codec;
    private readonly EclScriptCodec skipCodec;
    private readonly Stack<ushort> calls = new();
    private EclScript script = null!;

    /// <param name="memory">The game's script addresses.</param>
    /// <param name="layout">The operands each command reads.</param>
    /// <param name="skipLayout">The operands a command skipped by a condition is taken to have.</param>
    /// <param name="codeBase">The script address of a script's first code byte.</param>
    protected ScriptInterpreter(
        IScriptMemory memory, EclOpcodeLayout layout, EclOpcodeLayout skipLayout, IRandom random,
        ushort codeBase = EclScriptCodec.ZoneBase)
    {
        this.memory = memory ?? throw new ArgumentNullException(nameof(memory));
        this.layout = layout ?? throw new ArgumentNullException(nameof(layout));
        codec = new(layout, codeBase);
        skipCodec = new(skipLayout ?? throw new ArgumentNullException(nameof(skipLayout)), codeBase);
        Random = random ?? throw new ArgumentNullException(nameof(random));
    }

    protected IRandom Random { get; }

    /// <summary>The address of the next command.</summary>
    protected ushort Next { get; set; }

    /// <summary>The run is over: no further command is read.</summary>
    protected bool Stopped { get; set; }

    /// <summary>The six comparison flags (<see cref="ScriptComparison"/>).</summary>
    protected bool[] Comparison { get; } = new bool[ScriptComparison.Count];

    /// <summary>The strings of the current command's operands.</summary>
    // CoK and DKK gdvars.pas declare 10 slots; a longer menu would write past them.
    protected string[] Strings { get; } = Enumerable.Repeat(string.Empty, 256).ToArray();

    /// <summary>Where a division leaves its remainder, or null when the game keeps none.</summary>
    protected virtual ushort? DivisionRemainderAddress => null;

    /// <summary>Starts decoding a newly loaded script: its calls and comparison flags are cleared.</summary>
    protected void Begin(EclScript loaded)
    {
        script = loaded ?? throw new ArgumentNullException(nameof(loaded));
        Array.Clear(Comparison);
        calls.Clear();
    }

    /// <summary>Drops the return addresses, as when the game is reset between runs.</summary>
    protected void ForgetCalls() => calls.Clear();

    /// <summary>The address an entry point of the loaded script starts at.</summary>
    protected ushort EntryPoint(int index) => script.EntryPoints[index];

    /// <summary>The next command; <see cref="Next"/> moves past it.</summary>
    protected EclInstruction Fetch()
    {
        var instruction = codec.Decode(script, Next, Value);
        Next = (ushort)(Next + instruction.Length);
        return instruction;
    }

    /// <summary>Fills <see cref="Strings"/> from a command's operands.</summary>
    /// <returns>The first string before a counted list's strings replaced it, which a menu shows as its prompt.</returns>
    protected string LoadOperandStrings(EclInstruction instruction)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        // The string slots are filled from the first on each of the two reads (CoK and DKK eclmenu.pas:LoadEclVars).
        var operands = layout[instruction.Opcode];
        LoadStrings(instruction.Operands.Take(operands.Fixed));
        var first = Strings[0];
        if (operands.HasList)
        {
            LoadStrings(instruction.Operands.Skip(operands.Fixed));
        }
        return first;
    }

    /// <summary>How many operands a command reads before its list.</summary>
    protected int FixedOperands(byte opcode) => layout[opcode].Fixed;

    /// <summary>Runs a command every game runs the same way.</summary>
    /// <returns>False for a command the game must run.</returns>
    protected bool TryExecuteShared(EclInstruction instruction)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        var operands = instruction.Operands;
        switch (instruction.Opcode)
        {
            case 0x00:
                Exit();
                return true;
            case 0x01:
                Next = operands[0].Value;
                return true;
            case 0x02:
                Gosub(operands[0].Value);
                return true;
            case 0x03:
                if (IsString(operands[0]) || IsString(operands[1]))
                {
                    SetFlags(string.CompareOrdinal(Strings[0], Strings[1]));
                }
                else
                {
                    Compare(Value(operands[0]), Value(operands[1]));
                }
                return true;
            case >= 0x04 and <= 0x07:
                Arithmetic(instruction.Opcode, operands);
                return true;
            case 0x08:
                // 0 to the operand; 255 is not raised, so it rolls 0 to 254.
                var range = (byte)Value(operands[0]);
                var limit = range < byte.MaxValue ? range + 1 : range;
                Store(operands[1], (ushort)Random.Next(0, limit - 1));
                return true;
            case 0x09:
                if (IsString(operands[0]))
                {
                    memory.WriteString(operands[1].Value, Strings[0]);
                }
                else
                {
                    Store(operands[1], Value(operands[0]));
                }
                return true;
            case 0x13:
                if (calls.TryPop(out var address))
                {
                    Next = address;
                }
                else
                {
                    ReturnWithoutCall();
                }
                return true;
            case 0x14:
                ScriptComparison.SetMatch(Comparison, BothPairsMatch(operands));
                return true;
            case >= 0x16 and <= 0x1B:
                if (!Comparison[instruction.Opcode - 0x16])
                {
                    Skip();
                }
                return true;
            case 0x25 or 0x26:
                var choice = (byte)Value(operands[0]);
                var fixedOperands = FixedOperands(instruction.Opcode);
                if (choice < operands.Count - fixedOperands)
                {
                    var target = operands[fixedOperands + choice].Value;
                    if (instruction.Opcode == 0x25)
                    {
                        Next = target;
                    }
                    else
                    {
                        Gosub(target);
                    }
                }
                return true;
            case 0x2A:
                var entry = (ushort)(operands[0].Value + (byte)Value(operands[1]));
                Store(operands[2], memory.Read(entry, operands[2].Kind));
                return true;
            case 0x2F or 0x30:
                var first = Value(operands[0]);
                var second = Value(operands[1]);
                var result = (byte)(instruction.Opcode == 0x2F ? first & second : first | second);
                Compare(0, result);
                Store(operands[2], result);
                return true;
            case 0x35:
                memory.Write((ushort)(operands[1].Value + Value(operands[2])), Value(operands[0]), operands[0].Kind);
                return true;
            default:
                return false;
        }
    }

    /// <summary>Ends the run and forgets the calls.</summary>
    protected virtual void Exit()
    {
        Stopped = true;
        calls.Clear();
    }

    /// <summary>A RETURN with no call to go back to: the run ends, unless a game goes on with the next command.</summary>
    protected virtual void ReturnWithoutCall() => Exit();

    /// <summary>Whether operands 1 and 2 are equal, and 3 and 4; either pair can be strings.</summary>
    // DKK eclvm.pas:EclCompareAnd (589-613).
    protected virtual bool BothPairsMatch(IReadOnlyList<EclOperand> operands)
    {
        ArgumentNullException.ThrowIfNull(operands);
        bool first;
        bool second;
        if (IsString(operands[0]))
        {
            first = Strings[0] == Strings[1];
            second = IsString(operands[2]) ? Strings[2] == Strings[3] : Value(operands[2]) == Value(operands[3]);
        }
        else
        {
            first = Value(operands[0]) == Value(operands[1]);
            second = IsString(operands[2]) ? Strings[0] == Strings[1] : Value(operands[2]) == Value(operands[3]);
        }
        return first && second;
    }

    /// <summary>The string at a script address, as an operand gives it.</summary>
    protected virtual string ReadOperandString(ushort address) => memory.ReadString(address);

    protected static bool IsString(EclOperand operand)
    {
        ArgumentNullException.ThrowIfNull(operand);
        return operand.Kind is EclOperandKind.InlineString or EclOperandKind.StringAddress;
    }

    /// <summary>An operand's number (CoK and DKK eclmenu.pas:GetEclVar, DKK 201-219; PoR OVL07.PAS:OperandValue).</summary>
    protected ushort Value(EclOperand operand)
    {
        ArgumentNullException.ThrowIfNull(operand);
        return operand.Kind switch
        {
            EclOperandKind.WordAddress or EclOperandKind.ByteAddress => memory.Read(operand.Value, operand.Kind),
            // PORT DEFECT: DKK eclmenu.pas:217 reads an inline string used as a number from an address made with an earlier
            // command's high byte, as PoR OVL07.PAS:170 does; the port gives 0.
            EclOperandKind.InlineString => 0,
            _ => operand.Value,
        };
    }

    protected void Store(EclOperand destination, ushort value)
    {
        ArgumentNullException.ThrowIfNull(destination);
        memory.Write(destination.Value, value, destination.Kind);
    }

    private void Gosub(ushort target)
    {
        calls.Push(Next);
        Next = target;
    }

    // DKK eclvm.pas:EclIf and eclmenu.pas:SkipEclCmd (884-898); PoR OVL03.PAS:RunIfCompared.
    private void Skip()
    {
        var skipped = skipCodec.Decode(script, Next, Value);
        LoadStrings(skipped.Operands);
        Next = (ushort)(Next + skipped.Length);
    }

    private void LoadStrings(IEnumerable<EclOperand> operands)
    {
        var slot = 0;
        foreach (var operand in operands.Where(IsString))
        {
            Strings[slot++] = operand.Kind == EclOperandKind.InlineString ? operand.Text! : ReadOperandString(operand.Value);
        }
    }

    // DKK eclvm.pas:EclArithmetic (280-300); PoR OVL03.PAS:ArithmeticCommand: subtraction takes the first from the second.
    private void Arithmetic(byte opcode, IReadOnlyList<EclOperand> operands)
    {
        var first = Value(operands[0]);
        var second = Value(operands[1]);
        int answer;
        switch (opcode)
        {
            case 0x04:
                answer = first + second;
                break;
            case 0x05:
                answer = second - first;
                break;
            case 0x06:
                // Dividing by zero ends the original with a run-time error.
                answer = first / second;
                if (DivisionRemainderAddress is { } remainder)
                {
                    memory.Write(remainder, (byte)(first % second), EclOperandKind.ByteAddress);
                }
                break;
            default:
                answer = first * second;
                break;
        }
        Store(operands[2], (ushort)answer);
    }

    /// <summary>Sets the comparison flags from two numbers.</summary>
    protected void Compare(int left, int right) => SetFlags(left.CompareTo(right));

    private void SetFlags(int order) => ScriptComparison.Set(Comparison, order);
}
