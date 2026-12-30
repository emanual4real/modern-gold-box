using ModernGoldBox.Core.Items;

namespace ModernGoldBox.Core.Tests;

/// <summary>viewchar.pas:ToggleReadyItem (CoK 615-665, DKK 610-678) and PoR OVL19.PAS:547-630.</summary>
public sealed class ReadyRulesTests
{
    private const byte Fighter = 0x08;

    private static (ReadyFailure, int) Check(
        byte type = 1, byte slot = 0, byte hands = 0, int handsEquipped = 0, byte classMask = Fighter,
        bool refusedByGame = false, params int[] occupied) =>
        ReadyRules.Check(type, slot, hands, Fighter, handsEquipped, classMask, occupied.Contains, 30, 12, refusedByGame);

    [Fact]
    public void LaterTestsReplaceEarlierOnes()
    {
        Assert.Equal((ReadyFailure.HandsFull, 13), Check(slot: 13, hands: 1, handsEquipped: 2));
        Assert.Equal((ReadyFailure.SlotOccupied, 0), Check(hands: 1, handsEquipped: 2, occupied: 0));
        Assert.Equal((ReadyFailure.GameRule, 0), Check(refusedByGame: true, occupied: 0));
        Assert.Equal((ReadyFailure.SlotOccupied, 11), Check(type: 30, refusedByGame: true, occupied: 11));
        Assert.Equal((ReadyFailure.WrongClass, 0), Check(classMask: 0, occupied: 0));
    }

    [Fact]
    public void ARingIsRefusedOnlyWhenTheSecondFingerIsTaken()
    {
        Assert.Equal((ReadyFailure.None, 9), Check(slot: 9, occupied: 9));
        Assert.Equal((ReadyFailure.SlotOccupied, 9), Check(slot: 9, occupied: [9, 10]));
    }

    [Theory]
    [InlineData(30, 11)]
    [InlineData(12, 12)]
    public void AmmunitionNamesItsSlot(byte type, int slot) =>
        Assert.Equal((ReadyFailure.SlotOccupied, slot), Check(type: type, slot: 13, occupied: slot));
}
