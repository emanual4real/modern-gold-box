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

    public Money With(CoinType type, long value)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(value);
        return type switch
        {
            CoinType.Silver => this with { Silver = value },
            CoinType.Copper => this with { Copper = value },
            CoinType.Bronze => this with { Bronze = value },
            CoinType.Platinum => this with { Platinum = value },
            CoinType.Steel => this with { Steel = value },
            CoinType.Gems => this with { Gems = value },
            CoinType.Jewelry => this with { Jewelry = value },
            _ => throw new ArgumentOutOfRangeException(nameof(type)),
        };
    }

    public long Weight => checked(
        Silver + Copper + Bronze + Platinum + Steel + Gems + Jewelry);
}
