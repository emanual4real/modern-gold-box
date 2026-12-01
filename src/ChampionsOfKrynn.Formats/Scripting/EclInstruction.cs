namespace ChampionsOfKrynn.Formats.Scripting;

public sealed record EclInstruction(
    byte Opcode,
    ushort Address,
    IReadOnlyList<EclOperand> Operands,
    int Length);
