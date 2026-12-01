namespace ModernGoldBox.Engine;

public sealed record GridPath(IReadOnlyList<GridPoint> Points, int Cost)
{
    public bool ReachedDestination => Points.Count > 0;
}
