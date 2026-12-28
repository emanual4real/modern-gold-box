using PoolOfRadiance.Core.Characters;

namespace PoolOfRadiance.Core.Items;

/// <summary>What Pool of Radiance's coins are worth and how a price is paid from them.</summary>
public static class PoolCoins
{
    /// <summary>POOLVARS.PAS, CoinCopperValues: copper, silver, electrum, gold and platinum in copper. Gems and
    /// jewelry are not money until appraised.</summary>
    public static IReadOnlyList<int> CopperValues { get; } = [1, 10, 100, 200, 1000];

    private static int Gold => CopperValues[(int)CoinKind.Gold];

    /// <summary>OVL19.PAS:1208-1224, CharacterMoneyValueInGold: the coins in gold pieces, half a piece rounding up.</summary>
    public static int GoldValue(PoolCharacter character)
    {
        ArgumentNullException.ThrowIfNull(character);
        return (CopperValues.Select((value, kind) => value * character.Coins[kind]).Sum() + (Gold / 2)) / Gold;
    }

    /// <summary>OVL21.PAS:96-108, MoneyValueInGold: the value of coins lying in the pool.</summary>
    public static long GoldValue(IReadOnlyList<long> coins)
    {
        ArgumentNullException.ThrowIfNull(coins);
        return (CopperValues.Select((value, kind) => value * coins[kind]).Sum() + (Gold / 2)) / Gold;
    }

    /// <summary>
    /// OVL21.PAS:109-131, SetCharacterGold and SetPooledGold: the coins become the amount in the fewest platinum and
    /// gold pieces; gems and jewelry are kept.
    /// </summary>
    public static (long Platinum, long Gold) Fewest(long gold)
    {
        var perPlatinum = CopperValues[(int)CoinKind.Platinum] / Gold;
        return (gold / perPlatinum, gold % perPlatinum);
    }

    /// <summary>
    /// OVL16.PAS:2130-2162, PayGold: hands over coins from copper up, one more of each than needed, and takes the
    /// change back from platinum down.
    /// </summary>
    // SOURCE DEFECT: a character whose value only rounds up to the price has too few coins, and the source walks on
    // into the gems and past the value table (the kind is not bounded). C# cannot read past the table, so the payment
    // stops at platinum, short by less than a gold piece.
    public static void Pay(PoolCharacter character, int gold)
    {
        ArgumentNullException.ThrowIfNull(character);
        var owed = gold * Gold;
        for (var kind = 0; kind < CopperValues.Count && owed > 0; kind++)
        {
            var coins = Math.Min((owed / CopperValues[kind]) + 1, character.Coins[kind]);
            owed -= coins * CopperValues[kind];
            character.Coins[kind] = (ushort)(character.Coins[kind] - coins);
        }

        var change = -owed;
        for (var kind = CopperValues.Count - 1; kind >= 0 && change > 0; kind--)
        {
            var coins = change / CopperValues[kind];
            change -= coins * CopperValues[kind];
            character.Coins[kind] = unchecked((ushort)(character.Coins[kind] + coins));
        }
    }
}
