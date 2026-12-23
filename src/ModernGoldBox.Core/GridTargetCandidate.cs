namespace ModernGoldBox.Core;

public sealed record GridTargetCandidate<T>(
    T Target,
    GridPoint Position,
    byte IconSize);
