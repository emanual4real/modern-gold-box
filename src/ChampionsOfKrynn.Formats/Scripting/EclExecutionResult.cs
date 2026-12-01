using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Formats.Scripting;

public sealed record EclExecutionResult(
    EclInstruction Instruction,
    bool Stopped,
    bool WroteMemory = false,
    ushort? WrittenAddress = null,
    ushort? WrittenValue = null,
    ushort? ClockAmount = null,
    GameClockUnit? ClockUnit = null,
    EclEvent? Event = null);
