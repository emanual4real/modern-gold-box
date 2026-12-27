namespace ModernGoldBox.Core;

public sealed record GridLineResult(
    bool Reached,
    GridPoint StoppedAt,
    int DoubledDistance,
    IReadOnlyList<GridPoint> Points);
