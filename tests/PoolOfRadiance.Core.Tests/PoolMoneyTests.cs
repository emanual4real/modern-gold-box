using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Treasure;
using PoolOfRadiance.Core.Characters;
using PoolOfRadiance.Core.Items;

namespace PoolOfRadiance.Core.Tests;

/// <summary>OVL21.PAS:79-375, with the Krynn rules where they differ (user, 2026-12-27).</summary>
public sealed class PoolMoneyTests
{
    // Strength 10 carries 1500.
    private static PoolCharacter Member(params (CoinKind Kind, ushort Count)[] coins)
    {
        var character = new PoolCharacter();
        character.Abilities[(int)Ability.Strength] = 10;
        foreach (var (kind, count) in coins)
        {
            character.Coins[(int)kind] = count;
        }
        return character;
    }

    private static bool Trade(PoolCharacter giver, PoolCharacter taker, long amount) =>
        PartyMoneyRules.Trade(new PoolMoneyHolder(giver), new PoolMoneyHolder(taker), (int)CoinKind.Gold, amount);

    [Fact]
    public void TradedCoinsWeighOnTheTakerAtOnce()
    {
        var giver = Member((CoinKind.Gold, 2000));
        var taker = Member();

        Assert.True(Trade(giver, taker, 1500));
        Assert.False(Trade(giver, taker, 1));

        Assert.Equal((500, 1500), (giver.Coins[(int)CoinKind.Gold], taker.Coins[(int)CoinKind.Gold]));
    }

    [Fact]
    public void SharingFillsEachMemberAndLeavesTheRestInThePool()
    {
        var full = Member((CoinKind.Copper, 1499));
        var empty = Member();
        var pool = new long[PoolMoneyHolder.Kinds];
        pool[(int)CoinKind.Gems] = 7;

        var left = PartyMoneyRules.Share(
            [new PoolMoneyHolder(full), new PoolMoneyHolder(empty)], pool, [.. Enumerable.Range(0, pool.Length)]);

        Assert.False(left);
        Assert.Equal((1, 6), (full.Coins[(int)CoinKind.Gems], empty.Coins[(int)CoinKind.Gems]));
    }
}
