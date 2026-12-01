namespace ChampionsOfKrynn.Formats.Scripting;

public sealed class EclSession
{
    private readonly EclScriptCodec codec = new();

    public EclSession(EclScript script)
    {
        Script = script ?? throw new ArgumentNullException(nameof(script));
        Memory.LoadScript(script);
        State = new(script.EntryPoints[4]);
    }

    public EclScript Script { get; }
    public GbvmMemory Memory { get; } = new();
    public EclRunState State { get; }

    public EclInstruction Step()
    {
        var instruction = codec.Decode(Script, State.InstructionPointer);
        State.SetInstructionPointer(checked(
            (ushort)(State.InstructionPointer + instruction.Length)));
        return instruction;
    }
}
