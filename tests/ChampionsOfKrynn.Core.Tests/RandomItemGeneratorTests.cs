using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class RandomItemGeneratorTests
{
    [Theory]
    [InlineData(1, 75, 0)]
    [InlineData(4, 10, 0)]
    [InlineData(5, 5, 20)]
    [InlineData(9, 125, 0)]
    [InlineData(20, 250, 0)]
    [InlineData(28, 1, 0)]
    [InlineData(31, 150, 0)]
    [InlineData(36, 450, 0)]
    [InlineData(50, 10, 0)]
    [InlineData(59, 1, 0)]
    [InlineData(71, 175, 0)]
    [InlineData(2, 4, 20)]
    // money.pas:651-653: every kind without its own weight row weighs 4 and comes as 20.
    [InlineData(12, 4, 20)]
    [InlineData(30, 4, 20)]
    public void EquipmentWeightAndQuantityFollowSource(
        byte kind,
        int weight,
        int quantity)
    {
        var generator =
            new RandomItemGenerator(new FixedRandom(1));
        var item = generator.Generate(
            new(1),
            new(kind));

        Assert.Equal(weight, item.Weight);
        Assert.Equal(quantity, item.Quantity);
    }

    [Theory]
    [InlineData(1, 1000)]
    [InlineData(30, 75)]
    [InlineData(32, 1500)]
    [InlineData(34, 1750)]
    [InlineData(35, 2000)]
    [InlineData(36, 2500)]
    [InlineData(37, 1250)]
    [InlineData(50, 6000)]
    public void EquipmentValueFollowsKindMultiplier(
        byte kind,
        int value)
    {
        var generator =
            new RandomItemGenerator(new FixedRandom(1));

        var item = generator.Generate(
            new(1),
            new(kind));

        Assert.Equal(value, item.Value);
    }

    [Fact]
    public void LongSwordCanUseFixedSpecialRow()
    {
        var generator = new RandomItemGenerator(
            new SequenceRandom(10, 5));

        var item = generator.Generate(
            new(7),
            new(7));

        Assert.Equal((byte)88, item.FirstNameId);
        Assert.Equal((byte)90, item.SecondNameId);
        Assert.Equal((byte)7, item.ThirdNameId);
        Assert.Equal(1, item.Plus);
        Assert.Equal(1, item.SaveBonus);
        // money.pas:565: the fixed rows keep the unidentified mask every item starts with.
        Assert.Equal(0x06, item.UnidentifiedMask);
        Assert.Equal(0, item.Quantity);
        Assert.Equal(20, item.Weight);
        Assert.Equal(1500, item.Value);
        var data = Assert.IsType<RandomItemData>(
            item.Variant);
        Assert.Equal(
            [1, 51, 0],
            [
                data.First.Spell.ChampionsNumber,
                data.Second.Spell.ChampionsNumber,
                data.Third.Spell.ChampionsNumber,
            ]);
    }

    [Fact]
    public void ScrollUsesMageBookAndSpellLevelLists()
    {
        var generator = new RandomItemGenerator(
            new SequenceRandom(1, 2, 2, 2));

        var item = generator.Generate(
            new(9),
            new(39));

        var scroll = Assert.IsType<ScrollData>(
            item.Variant);
        Assert.Equal(34, scroll.First.Spell.ChampionsNumber);
        Assert.Equal(100, item.FirstNameId);
        Assert.Equal(40, item.SecondNameId);
        // money.pas:677-679: the second mage list is named 119.
        Assert.Equal(119, item.ThirdNameId);
        Assert.Equal(0x24, item.UnidentifiedMask);
        Assert.Equal(300, item.Value);
    }

    [Fact]
    public void ScrollFromTheThirdBookTakesItsNameAndMask()
    {
        // money.pas:672-676 and 721-723: a 1 on the d2 is the third book, name 120, mask bit $10.
        var generator = new RandomItemGenerator(
            new SequenceRandom(1, 1, 2, 2));

        var item = generator.Generate(
            new(9),
            new(39));

        var scroll = Assert.IsType<ScrollData>(
            item.Variant);
        Assert.Equal(30, scroll.First.Spell.ChampionsNumber);
        Assert.Equal(120, item.ThirdNameId);
        Assert.Equal(0x14, item.UnidentifiedMask);
    }

    [Theory]
    [InlineData(48)]
    [InlineData(52)]
    [InlineData(53)]
    public void FixedRowItemsStartUnidentified(byte kind)
    {
        // money.pas:565 sets mask $06; the fixed rows (739-749) leave it.
        var item = new RandomItemGenerator(new FixedRandom(1)).Generate(
            new(10),
            new(kind));

        Assert.Equal(0x06, item.UnidentifiedMask);
    }

    [Fact]
    public void Kind48UsesFirstFixedRowRange()
    {
        var generator = new RandomItemGenerator(
            new FixedRandom(1));

        var item = generator.Generate(
            new(10),
            new(48));

        Assert.Equal(95, item.FirstNameId);
        Assert.Equal(90, item.SecondNameId);
        Assert.Equal(53, item.ThirdNameId);
        Assert.Equal(1, item.Weight);
        Assert.Equal(200, item.Value);
        Assert.IsType<RandomItemData>(item.Variant);
    }

    private sealed class FixedRandom(int value) :
        IRandom
    {
        public int Next(
            int minimumInclusive,
            int maximumInclusive) =>
            Math.Clamp(
                value,
                minimumInclusive,
                maximumInclusive);
    }

    private sealed class SequenceRandom(
        params int[] values) : IRandom
    {
        private int index;

        public int Next(
            int minimumInclusive,
            int maximumInclusive)
        {
            Assert.InRange(
                index,
                0,
                values.Length - 1);
            return Math.Clamp(
                values[index++],
                minimumInclusive,
                maximumInclusive);
        }
    }
}
