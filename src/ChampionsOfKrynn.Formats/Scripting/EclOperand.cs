namespace ChampionsOfKrynn.Formats.Scripting;

public sealed record EclOperand(
    EclOperandKind Kind,
    ushort Value,
    string? Text = null);
