using ModernGoldBox.Core.Items;

namespace ModernGoldBox.Core.Tests;

/// <summary>charhlp.pas:402-433 (CoK) and RES12.PAS:338-375, 738-744 (Pool of Radiance).</summary>
public sealed class ArmorClassBonusesTests
{
    [Fact]
    public void IgnoresKindsWithoutArmorFlag()
    {
        var bonuses = new ArmorClassBonuses(0);

        bonuses.Add(2, 5, 3, 2);

        Assert.All(bonuses.Values, value => Assert.Equal(0, value));
        Assert.Equal(0, bonuses.SaveBonus);
    }

    [Fact]
    public void ShieldSetsShieldFigure()
    {
        var bonuses = new ArmorClassBonuses(0);

        bonuses.Add(1, 0x84, 2, 0);

        Assert.Equal(6, bonuses.Values[1]);
    }

    [Fact]
    public void PlainPlussesAccumulateAndRingsKeepBest()
    {
        var bonuses = new ArmorClassBonuses(0);

        bonuses.Add(3, 0x80, 2, 1);
        bonuses.Add(3, 0x80, 3, 2);
        bonuses.Add(9, 0x80, 2, 0);
        bonuses.Add(9, 0x80, 4, 0);

        Assert.Equal(5, bonuses.Values[2]);
        Assert.Equal(4, bonuses.Values[3]);
        Assert.Equal(3, bonuses.SaveBonus);
    }

    [Fact]
    public void KeepsBestArmorAndMarksNewMagicalArmorOnly()
    {
        var bonuses = new ArmorClassBonuses(0);

        bonuses.Add(3, 0x83, 1, 0);
        bonuses.Add(2, 0x83, 2, 0);
        bonuses.Add(3, 0x83, 4, 0);

        Assert.Equal(7, bonuses.Values[4]);
        Assert.True(bonuses.IsMagicArmor);
    }

    [Fact]
    public void TotalsAddAllFromTheFrontAndDropDexterityAndShieldBehind()
    {
        var bonuses = new ArmorClassBonuses(2);
        bonuses.Add(1, 0x81, 0, 0);
        bonuses.Add(3, 0x80, 1, 0);
        bonuses.Add(9, 0x80, 1, 0);

        Assert.Equal((55, 50), bonuses.Totals(50));
    }

    [Fact]
    public void MagicArmorDropsTheRingPlus()
    {
        var bonuses = new ArmorClassBonuses(0);
        bonuses.Add(9, 0x80, 2, 0);
        bonuses.Add(2, 0xB6, 1, 0);

        Assert.Equal((55, 53), bonuses.Totals(50));
    }

    [Fact]
    public void WorseArmorThanNoneLeavesTheUnarmoredFigure()
    {
        var bonuses = new ArmorClassBonuses(-1);
        bonuses.Add(2, 0x82, 0, 0);

        Assert.Equal((49, 48), bonuses.Totals(50));
    }
}
