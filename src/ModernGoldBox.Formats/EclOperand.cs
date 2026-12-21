namespace ModernGoldBox.Formats;

public sealed record EclOperand(
    EclOperandKind Kind,
    ushort Value,
    string? Text = null);
