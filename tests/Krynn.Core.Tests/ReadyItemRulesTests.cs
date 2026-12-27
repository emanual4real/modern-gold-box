using Krynn.Core.Items;

namespace Krynn.Core.Tests;

public sealed class ReadyItemRulesTests
{
    private const byte Fighter = 0x08;

    private static ReadyRefusal Check(byte type, ItemWearer wearer, byte slot = 0, byte hands = 0, params int[] occupied) =>
        ReadyItemRules.Check(new(type, slot, hands, Fighter, 0), wearer, occupied.Contains).Refusal;

    private static ItemWearer Wearer(int hands = 0, int thiefLevel = 0, bool kender = false, byte classMask = Fighter) =>
        new(hands, 1, thiefLevel, kender, classMask);

    [Fact]
    public void LaterTestsReplaceEarlierOnes()
    {
        // viewchar.pas:ToggleReadyItem (CoK 615-665, DKK 610-678).
        Assert.Equal(ReadyRefusal.SlotOccupied, Check(1, Wearer(hands: 2), hands: 1, occupied: 0));
        Assert.Equal(ReadyRefusal.WrongClass, Check(1, Wearer(classMask: 0), occupied: 0));
        Assert.Equal(ReadyRefusal.KenderOnly, Check(67, Wearer()));
        Assert.Equal(ReadyRefusal.None, Check(67, Wearer(kender: true)));
    }

    [Fact]
    public void RingsAndAmmunitionNameTheSlotInTheWay()
    {
        Assert.Equal(ReadyRefusal.None, Check(1, Wearer(), slot: 9, occupied: 9));
        Assert.Equal((ReadyRefusal.SlotOccupied, 9), ReadyItemRules.Check(new(1, 9, 0, Fighter, 0), Wearer(), slot => true));
        Assert.Equal((ReadyRefusal.SlotOccupied, 11), ReadyItemRules.Check(new(30, 13, 0, Fighter, 0), Wearer(), slot => slot == 11));
    }

    [Theory]
    [InlineData(0, ReadyRefusal.WrongMagicalOrder)]
    [InlineData(9, ReadyRefusal.ThiefLevelTooLow)]
    [InlineData(10, ReadyRefusal.None)]
    public void AThiefOfLevelTenReadiesAnyMageScroll(int thiefLevel, ReadyRefusal expected)
    {
        // DKK's rule for both games (user, 2026-12-26).
        Assert.Equal(expected, Check(39, Wearer(thiefLevel: thiefLevel)));
    }
}
