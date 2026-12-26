using ModernGoldBox.Presentation;

namespace ModernGoldBox.Presentation.Tests;

public sealed class DungeonViewTablesTests
{
    // CoK gdconsts.pas:313-314 skyMapArr lists the same eight colors twice; DKK's skyColors lists them once.
    [Theory]
    [InlineData(0, 0)]
    [InlineData(3, 11)]
    [InlineData(7, 14)]
    [InlineData(11, 11)]
    public void SkyColorFollowsTheSourceTable(int selector, byte color) =>
        Assert.Equal(color, DungeonViewTables.SkyColor(selector));

    // gdconsts.pas viewSliceTable: each form's symbols follow the one before it in the wall definition, which holds 156.
    [Fact]
    public void SliceFormsFillAWallDefinition()
    {
        var next = 0;
        for (var form = 0; form < DungeonViewTables.SliceSymbolStart.Length; form++)
        {
            Assert.Equal(next, DungeonViewTables.SliceSymbolStart[form]);
            next += DungeonViewTables.SliceColumns[form] * DungeonViewTables.SliceRows[form];
        }

        Assert.Equal(156, next);
    }
}
