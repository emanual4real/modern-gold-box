using ModernGoldBox.Core.Treasure;

namespace ModernGoldBox.Core.Tests.Treasure;

public sealed class PartyMoneyRulesTests
{
    private sealed class Holder(byte npc, long capacity, long encumbrance = 0) : IMoneyHolder
    {
        private readonly long[] coins = new long[3];

        public byte Npc => npc;

        public long CarryingCapacity => capacity;

        public long Encumbrance { get; set; } = encumbrance;

        public long Coins(int type) => coins[type];

        public void SetCoins(int type, long count) => coins[type] = count;
    }

    private static readonly int[] Types = [0, 1, 2];

    [Fact]
    public void ShareDividesByTheMembersPaid()
    {
        // money.pas (CoK 316-385, DKK 235-304) divided by the animated member too and left coins behind.
        var player = new Holder(0, 1000);
        var animated = new Holder(0xB3, 1000);
        long[] pool = [5, 0, 0];

        var left = PartyMoneyRules.Share([player, animated], pool, Types);

        Assert.False(left);
        Assert.Equal(5, player.Coins(0));
        Assert.Equal(0, animated.Coins(0));
        Assert.Equal(0, pool[0]);
    }

    [Fact]
    public void SharePoolIsNotLimitedTo16Bits()
    {
        var who = new Holder(0, 1_000_000);
        long[] pool = [70_000, 0, 0];

        PartyMoneyRules.Share([who], pool, Types);

        Assert.Equal(70_000, who.Coins(0));
    }

    [Fact]
    public void ShareLeavesWhatCannotBeCarriedInThePool()
    {
        var who = new Holder(0, 10, 4);
        long[] pool = [9, 0, 0];

        var left = PartyMoneyRules.Share([who], pool, Types);

        Assert.True(left);
        Assert.Equal(6, who.Coins(0));
        Assert.Equal(3, pool[0]);
    }

    [Fact]
    public void ShareGivesAnOverCapacityMemberNothing()
    {
        // The source read capacity - encumbrance as a Word, which wrapped and gave this member everything.
        var over = new Holder(0, 10, 20);
        long[] pool = [5, 0, 0];

        PartyMoneyRules.Share([over], pool, Types);

        Assert.Equal(0, over.Coins(0));
        Assert.Equal(5, pool[0]);
    }

    [Fact]
    public void TakeIsCutToThePoolBeforeTheOverloadTest()
    {
        var who = new Holder(0, 10, 8);
        long[] pool = [2, 0, 0];

        Assert.True(PartyMoneyRules.Take(who, pool, 0, 100, out var taken));
        Assert.Equal(2, taken);
        Assert.Equal(10, who.Encumbrance);
        Assert.Equal(0, pool[0]);
        pool[0] = 1;
        Assert.False(PartyMoneyRules.Take(who, pool, 0, 100, out _));
        Assert.Equal(1, pool[0]);
    }

    [Fact]
    public void TakeReadsTheWholePool()
    {
        var who = new Holder(0, 1_000_000);
        long[] pool = [70_000, 0, 0];

        PartyMoneyRules.Take(who, pool, 0, 70_000, out var taken);

        Assert.Equal(70_000, taken);
        Assert.Equal(0, pool[0]);
    }

    [Fact]
    public void GivePutsWhatDoesNotFitInThePool()
    {
        var who = new Holder(0, 10, 7);
        long[] pool = [0, 0, 0];

        Assert.True(PartyMoneyRules.Give(who, pool, 0, 5));
        Assert.Equal(3, who.Coins(0));
        Assert.Equal(2, pool[0]);
    }

    [Fact]
    public void PoolTakesOnlyNpcZeroAndAnimated()
    {
        var player = new Holder(0, 100, 5);
        player.SetCoins(1, 5);
        var npc = new Holder(1, 100, 5);
        npc.SetCoins(1, 5);
        long[] pool = [0, 0, 0];

        PartyMoneyRules.Pool([player, npc], pool, Types);

        Assert.Equal(5, pool[1]);
        Assert.Equal(0, player.Encumbrance);
        Assert.Equal(5, npc.Coins(1));
    }

    [Fact]
    public void TradeNeedsRoomInTheReceiver()
    {
        var giver = new Holder(0, 100, 10);
        giver.SetCoins(0, 10);
        var full = new Holder(0, 5, 5);

        Assert.False(PartyMoneyRules.Trade(giver, full, 0, 1));
        Assert.True(PartyMoneyRules.Trade(giver, new Holder(0, 100), 0, 4));
        Assert.Equal(6, giver.Coins(0));
        Assert.Equal(6, giver.Encumbrance);
    }
}
