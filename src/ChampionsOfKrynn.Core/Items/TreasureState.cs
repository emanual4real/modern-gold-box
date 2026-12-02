namespace ChampionsOfKrynn.Core.Items;

public sealed record TreasureState(
    Money Money,
    bool HasItems)
{
    public bool HasMoney =>
        Enum.GetValues<CoinType>()
            .Any(type => Money[type] != 0);
}
