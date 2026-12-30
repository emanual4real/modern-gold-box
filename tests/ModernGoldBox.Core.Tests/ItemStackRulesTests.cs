using ModernGoldBox.Core.Items;

namespace ModernGoldBox.Core.Tests;

public sealed class ItemStackRulesTests
{
    private sealed class Stack : IStackableItem
    {
        public byte Quantity { get; set; }
        public int NameKey { get; set; } = 1;
        public byte BaseType { get; set; } = 1;
        public sbyte Plus { get; set; }
        public sbyte SaveBonus { get; set; }
        public bool Cursed { get; set; }
        public bool Equipped { get; set; }
        public ushort Weight { get; set; } = 1;
        public byte Charges { get; set; }
        public byte Effect { get; set; }
        public byte Special { get; set; }
    }

    private static Stack Of(int quantity) => new() { Quantity = (byte)quantity };

    [Fact]
    public void JoinMergesAcrossWeightsAndSpillsPast255()
    {
        // viewchar.pas:JoinItem; the weight test is dropped by the user's decision (2026-12-26).
        var destination = Of(200);
        var heavier = new Stack { Quantity = 100, Weight = 9 };
        var other = new Stack { Quantity = 1, Plus = 1 };
        List<Stack> items = [destination, heavier, other];

        Assert.Equal(0, ItemStackRules.Join(items, destination, stack => items.Remove(stack)));

        Assert.Equal((255, 45, 1), (destination.Quantity, heavier.Quantity, other.Quantity));
    }

    [Fact]
    public void AStackPassesTheItemLimitButNotTheWeightLimit()
    {
        // viewchar.pas:CannotCarryItem (DKK 1082-1110).
        var item = Of(2);
        var joins = ItemStackRules.JoinsCarriedStack([Of(3)], item);

        Assert.True(joins);
        Assert.False(ItemStackRules.CannotCarry(16, joins, 0, 100, item));
        Assert.True(ItemStackRules.CannotCarry(16, false, 0, 100, item));
        Assert.True(ItemStackRules.CannotCarry(1, joins, 99, 100, item));
    }

    [Theory]
    [InlineData(0, 10, 10)]
    [InlineData(3, 10, 30)]
    [InlineData(2, 40000, 14464)]
    public void AStackWeighsItsItemsAsAWord(int quantity, int weight, int expected) =>
        Assert.Equal(expected, ItemStackRules.StackWeight(new Stack { Quantity = (byte)quantity, Weight = (ushort)weight }));

    [Fact]
    public void HalvingRoundsDownAndRefusesASingleItem()
    {
        var item = Of(5);
        Assert.Equal(2, ItemStackRules.TakeHalf(item));
        Assert.Equal(3, item.Quantity);
        Assert.Equal(0, ItemStackRules.TakeHalf(Of(1)));
    }

    [Fact]
    public void OnlyAPendingSpellOnAScrollAsksBeforeRemoval()
    {
        // viewchar.pas:CheckItemAvail.
        var item = new Stack { Special = 0x81 };
        Assert.Equal(ItemRemovalAvailability.PendingScribing, ItemStackRules.CheckRemoval(item, true));
        Assert.Equal(ItemRemovalAvailability.Available, ItemStackRules.CheckRemoval(item, false));
        item.Equipped = true;
        Assert.Equal(ItemRemovalAvailability.MustUnready, ItemStackRules.CheckRemoval(item, true));
    }
}
