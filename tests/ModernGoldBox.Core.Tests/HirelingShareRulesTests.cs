using ModernGoldBox.Core.Treasure;

namespace ModernGoldBox.Core.Tests;

public sealed class HirelingShareRulesTests
{
    // CoK postcbt.pas:NpcTreasureShare and PoR OVL05.PAS:603-636: a player counts one share and a hireling its own; the
    // hirelings' part of each kind is taken in whole shares.
    [Fact]
    public void HirelingsTakeTheirSharesOfEachKind()
    {
        long[] money = [100, 1, 0];

        Assert.True(HirelingShareRules.Take([null, 1, 2], money));

        Assert.Equal([25L, 1, 0], money);
    }

    [Fact]
    public void NothingIsTakenWithoutShares()
    {
        long[] money = [100];

        Assert.False(HirelingShareRules.Take([null, 0], money));

        Assert.Equal(100, money[0]);
    }

    // SOURCE DEFECT: the quotient is a byte.
    [Fact]
    public void TheShareIsCutToAByte()
    {
        long[] money = [600];

        _ = HirelingShareRules.Take([null, 1], money);

        Assert.Equal(600 - (300 % 256), money[0]);
    }
}
