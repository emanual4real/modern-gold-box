namespace ChampionsOfKrynn.Core.Combat;

public readonly record struct CombatPosition
{
    public const int MaximumX = 49;
    public const int MaximumY = 24;

    public CombatPosition(int x, int y)
    {
        if (x is < 0 or > MaximumX)
        {
            throw new ArgumentOutOfRangeException(nameof(x));
        }

        if (y is < 0 or > MaximumY)
        {
            throw new ArgumentOutOfRangeException(nameof(y));
        }

        X = x;
        Y = y;
    }

    public int X { get; }
    public int Y { get; }
}
