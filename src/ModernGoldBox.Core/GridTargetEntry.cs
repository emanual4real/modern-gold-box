namespace ModernGoldBox.Engine;

public sealed record GridTargetEntry<T>(
    T Target,
    int DoubledDistance,
    GridDirection Direction);
