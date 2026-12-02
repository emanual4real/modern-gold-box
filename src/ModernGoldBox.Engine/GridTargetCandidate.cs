namespace ModernGoldBox.Engine;

public sealed record GridTargetCandidate<T>(
    T Target,
    GridPoint Position,
    byte IconSize);
