using Krynn.Core.Characters;

namespace Krynn.Core.Tests;

// The tables of CoK charhlp/classcal and DKK GDConsts (docs/dev/krynn/dkk/compare/classcal.md): the same data, DKK to level 18.
public sealed class KrynnClassTablesTests
{
    [Fact]
    public void TheTablesHaveTheShapeOfTheSources()
    {
        Assert.Equal(8, KrynnClassTables.Thac0.Length);
        Assert.All(KrynnClassTables.Thac0, row => Assert.Equal(19, row.Length));
        Assert.Equal(18, KrynnClassTables.ThiefSkillBase.Length);
        Assert.All(KrynnClassTables.ThiefSkillBase, row => Assert.Equal(8, row.Length));
        Assert.Equal(7, KrynnClassTables.ThiefSkillRaceAdjust.Length);
        Assert.Equal(11, KrynnClassTables.ThiefSkillDexterityAdjust.Length);
    }

    [Fact]
    public void TheFirstTwelveLevelsAreChampionsOfKrynnsTable()
    {
        Assert.Equal([40, 40, 40, 40, 42, 42, 42, 44, 44, 44, 46, 46, 46], KrynnClassTables.Thac0[0][..13].Select(v => (int)v));
        Assert.Equal([100, 77, 75, 94, 77, 35, 99, 65], KrynnClassTables.ThiefSkillBase[11].Select(v => (int)v));
    }
}
