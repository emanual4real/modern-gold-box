using ModernGoldBox.Core;
using ModernGoldBox.Core.Items;
using PoolOfRadiance.Core.Items;

namespace PoolOfRadiance.Core.Tests;

public sealed class PoolRandomTreasureTests
{
    private sealed class Dice(params int[] rolls) : IRandom
    {
        private readonly Queue<int> queue = new(rolls);

        public List<int> Sides { get; } = [];

        public int Left => queue.Count;

        public int Next(int minimumInclusive, int maximumInclusive)
        {
            Sides.Add(maximumInclusive);
            return queue.Dequeue();
        }
    }

    private static string Values(Item item) =>
        $"{item.Type:X2} {Convert.ToHexString([.. item.NameIds])} +{item.Plus}/{item.SaveBonus} {item.UnidentifiedMask} " +
        $"{item.Weight} x{item.Quantity} {item.Value} {item.Charges:X2}{item.Effect:X2}{item.Special:X2}";

    // OVL21.PAS:531-660: a weapon or armor gets a bonus from a d20 and the values of its kind.
    [Theory]
    [InlineData(0x24, 1, "24 00A224 +1/0 6 60 x0 2000 000000")]
    [InlineData(0x32, 15, "32 A33132 +2/0 4 150 x0 4000 000000")]
    [InlineData(0x3A, 20, "3A A4303A +3/0 4 450 x0 15000 000000")]
    [InlineData(0x1C, 1, "1C 00A21C +1/0 6 40 x10 150 000000")]
    [InlineData(0x49, 1, "49 00A23D +1/0 6 40 x10 150 000000")]
    [InlineData(0x4D, 20, "4D DCA74F +8/0 6 10 x0 24000 000000")]
    [InlineData(0x5D, 1, "5D A2E042 +1/0 6 1 x0 2000 000000")]
    public void ArmsGetABonus(int kind, int die, string expected) =>
        Assert.Equal(expected, Values(PoolRandomTreasure.Build((byte)kind, new Dice(die))));

    // OVL21.PAS:543-548 and 716-733: a 5 gives a javelin the row at $90.
    [Fact]
    public void AJavelinMayTakeTheShiftedRow() =>
        Assert.Equal("15 00E5A7 +1/1 6 88 x0 25 700048", Values(PoolRandomTreasure.Build(0x15, new Dice(1, 5))));

    [Theory]
    [InlineData(0x45, 1, "45 EEA742 +1/1 6 1 x0 5000 001B80")]
    [InlineData(0x45, 7, "45 E3A742 +1/1 6 1 x0 7500 00388B")]
    [InlineData(0x47, 6, "47 BBA740 +1/1 6 1 x0 800 030300")]
    [InlineData(0x47, 11, "47 000000 +0/0 6 0 x0 0 000000")]
    [InlineData(0x46, 8, "46 BAA749 +1/1 6 150 x0 25000 000000")]
    [InlineData(0x4E, 3, "4E 000000 +0/0 6 0 x0 0 000000")]
    public void OtherKindsTakeARow(int kind, int die, string expected) =>
        Assert.Equal(expected, Values(PoolRandomTreasure.Build((byte)kind, new Dice(die))));

    [Fact]
    public void TheOnlyRowOfAKindNeedsNoDie()
    {
        Assert.Equal("5C AAA758 +2/2 6 25 x0 17500 005985", Values(PoolRandomTreasure.Build(0x5C, new Dice())));
        Assert.Equal("43 E5A758 +1/1 6 25 x0 6000 004886", Values(PoolRandomTreasure.Build(0x43, new Dice())));
    }

    // OVL21.PAS:662-686: a scroll of one to three spells, 300 gold for each step of its band.
    [Fact]
    public void AScrollHoldsItsSpells()
    {
        var dice = new Dice(2, 1, 13, 3, 11);

        var scroll = PoolRandomTreasure.Build(0x3D, dice);

        Assert.Equal("3D 00D3D1 +1/0 6 25 x0 1200 153700", Values(scroll));
        Assert.Equal([0x15, 0x37, 0], scroll.ScrollSpells!.Select(spell => (int)spell.Spell));
        Assert.Equal([3, 3, 13, 3, 11], dice.Sides);
    }

    // OVL03.PAS:1363-1403: the kind of each roll; arrows take one more die for their bonus.
    [Theory]
    [InlineData(new[] { 1, 36, 1 }, 36)]
    [InlineData(new[] { 1, 45, 1 }, 59)]
    [InlineData(new[] { 1, 60, 8, 1 }, 34)]
    [InlineData(new[] { 60, 94, 1 }, 0x49)]
    [InlineData(new[] { 61, 1, 1, 1 }, 0x3D)]
    [InlineData(new[] { 92, 1, 1, 1 }, 0x3E)]
    [InlineData(new[] { 93, 15 }, 0x5C)]
    [InlineData(new[] { 99, 1 }, 0x45)]
    public void EachRollPicksAKind(int[] rolls, int kind)
    {
        var dice = new Dice(rolls);

        var item = Assert.Single(PoolRandomTreasure.Roll(1, dice));

        Assert.Equal((kind, 0), ((int)item.Type, dice.Left));
    }

    [Fact]
    public void AFortyEightKeepsTheKindBefore()
    {
        var kinds = PoolRandomTreasure.Roll(2, new Dice(1, 36, 1, 1, 48, 20)).Select(item => (int)item.Type);

        Assert.Equal([36, 36], kinds);
        Assert.Empty(PoolRandomTreasure.Roll(1, new Dice(1, 49)));
    }
}
