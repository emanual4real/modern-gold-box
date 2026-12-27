using ChampionsOfKrynn.Core.Items;
using ModernGoldBox.Presentation;

namespace ChampionsOfKrynn.Presentation.Shop;

/// <summary>money.pas:TakeMoneyMenu's list of the coins in the pool, for the loot, shop and temple screens.</summary>
internal static class TreasureCoinRows
{
    // gdconsts.pas:moneyNames, indexed by CoinType.
    private static readonly string[] MoneyNames = ["Silver", "Copper", "Bronze", "Platinum", "Steel", "Gems", "Jewelry"];

    // money.pas:TakeMoneyMenu, lines 481-496: each coin is put at the front, so Jewelry comes first.
    public static IReadOnlyList<TreasureCoin> Of(Money pool)
    {
        var coins = new List<TreasureCoin>();
        for (var index = (int)CoinType.Jewelry; index >= (int)CoinType.Silver; index--)
        {
            var coin = (CoinType)index;
            var amount = pool[coin];
            if (amount > 0)
            {
                coins.Add(new(
                    index,
                    $"{MoneyNames[index]} {amount}",
                    // TMoneyW(treasureMoney)[mType].lo: the low word of the amount.
                    unchecked((ushort)amount),
                    coin == CoinType.Gems
                        ? $"How Many {TakeTypeName(coin)}will you take? "
                        : $"How much {TakeTypeName(coin)}will you take? "));
            }
        }
        return coins;
    }

    // money.pas:ParseMoneyType, lines 418-455.
    private static string TakeTypeName(CoinType coin) =>
        coin switch
        {
            CoinType.Gems => "Gems ",
            CoinType.Platinum => "platinum ",
            CoinType.Bronze => "bronze ",
            CoinType.Silver => "silver ",
            CoinType.Steel => "steel ",
            CoinType.Copper => "Copper ",
            CoinType.Jewelry => "Jewelry ",
            _ => string.Empty,
        };
}
