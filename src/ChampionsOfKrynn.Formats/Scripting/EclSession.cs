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
