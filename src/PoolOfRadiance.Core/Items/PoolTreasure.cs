using ModernGoldBox.Core.Items;
using PoolOfRadiance.Core.Characters;

namespace PoolOfRadiance.Core.Items;

/// <summary>
/// The treasure lying before the party (PooledItems and PooledMoney): what a script lays out (command 39), what a shop
/// sells and where the party's money is pooled.
/// </summary>
public sealed class PoolTreasure
{
    /// <summary>The items, the last laid out first.</summary>
    public List<Item> Items { get; } = [];

    /// <summary>Indexed by <see cref="CoinKind"/>.</summary>
    public long[] Money { get; } = new long[Enum.GetValues<CoinKind>().Length];

    public bool HasMoney => Money.Any(amount => amount != 0);

    public void ClearMoney() => Array.Clear(Money);

    public void Clear()
    {
        Items.Clear();
        ClearMoney();
    }
}
