namespace ChampionsOfKrynn.Formats.Scripting;

public sealed record EclExecutionResult(
    EclInstruction Instruction,
    bool Stopped,
    bool WroteMemory = false,
    ushort? WrittenAddress = null,
    ushort? WrittenValue = null);
