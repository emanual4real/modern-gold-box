namespace ChampionsOfKrynn.Core.Items;

public sealed record Money(long Silver, long Copper, long Bronze, long Platinum, long Steel, long Gems, long Jewelry)
{
    public static Money Empty { get; } = new(0, 0, 0, 0, 0, 0, 0);

    public long this[CoinType type] => type switch
    {
        CoinType.Silver => Silver,
        CoinType.Copper => Copper,
        CoinType.Bronze => Bronze,
        CoinType.Platinum => Platinum,
        CoinType.Steel => Steel,
        CoinType.Gems => Gems,
        CoinType.Jewelry => Jewelry,
        _ => throw new ArgumentOutOfRangeException(nameof(type)),
    };
}
