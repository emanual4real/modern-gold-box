namespace ModernGoldBox.Engine;

public readonly record struct GridPoint(int X, int Y)
{
    public static GridPoint Zero { get; } = new(0, 0);
}
