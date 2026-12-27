namespace ModernGoldBox.Core;

public sealed record GridPath(IReadOnlyList<GridPoint> Points, int Cost)
{
    public bool ReachedDestination => Points.Count > 0;
}
