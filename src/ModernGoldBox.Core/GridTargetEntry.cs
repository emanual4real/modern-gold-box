namespace ModernGoldBox.Core;

public sealed record GridTargetEntry<T>(
    T Target,
    int DoubledDistance,
    GridDirection Direction);
