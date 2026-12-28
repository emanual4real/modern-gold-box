namespace ModernGoldBox.Formats.Tests;

public sealed class WallSetRulesTests
{
    // CoK view3d.pas:524, 542 and 548-556, and PoR OVL29.PAS:LoadWallSet (486-545).
    [Fact]
    public void ALaterSlotMovesItsSymbolsAndASetOfABlockHasItsOwn()
    {
        Assert.Equal((0, 70, 140), (WallSetRules.SymbolShift(1), WallSetRules.SymbolShift(2), WallSetRules.SymbolShift(3)));
        Assert.Equal((5, 51, 53), (WallSetRules.SymbolBlock(5, 0, 1), WallSetRules.SymbolBlock(5, 0, 3), WallSetRules.SymbolBlock(5, 2, 3)));
    }

    // CoK view3d.pas:536-558: only the first slot names the load.
    [Fact]
    public void OnlyTheFirstSlotKeepsTheLoad() =>
        Assert.Equal([(2, (short)5, (short)2), (3, (short)-1, (short)-1)], WallSetRules.SlotRecords(2, 3, 5));
}
