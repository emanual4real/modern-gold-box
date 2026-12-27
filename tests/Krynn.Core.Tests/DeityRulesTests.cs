using Krynn.Core.Deities;

namespace Krynn.Core.Tests;

public sealed class DeityRulesTests
{
    [Fact]
    public void NamesFollowTheDeityIds()
    {
        Assert.Equal("Mishakal", DeityRules.NameOf((int)Deity.Mishakal));
        Assert.Equal("None", DeityRules.NameOf(0));
        Assert.Equal("Shinare", DeityRules.NameOf(7));
        Assert.Null(DeityRules.NameOf(8));
        Assert.Equal(8, DeityRules.Names.Count);
    }

    [Theory]
    [InlineData(true, new sbyte[] { 6 })]
    [InlineData(false, new sbyte[] { 1, 2, 3, 4, 5, 6, 7 })]
    public void DwarvesFollowOnlyReorx(bool dwarf, sbyte[] expected)
        => Assert.Equal(expected, DeityRules.Choices(dwarf));

    [Theory]
    [InlineData(0, 0)]
    [InlineData(4, 0)]
    [InlineData(5, 1)]
    [InlineData(7, 1)]
    public void ProgressionRowSplitsAtDeityFour(sbyte deity, byte row)
        => Assert.Equal(row, DeityRules.ProgressionIndex(deity));

    [Theory]
    [InlineData(0, 0xFF)]
    [InlineData(1, 0x15)]
    [InlineData(4, 0x15)]
    [InlineData(5, 0x2E)]
    [InlineData(7, 0x2E)]
    public void DeitiesAllowTheirAlignments(sbyte deity, byte mask)
        => Assert.Equal(mask, DeityRules.AlignmentMask(deity));

    [Theory]
    [InlineData(3, false, 1)]
    [InlineData(6, true, 1)]
    [InlineData(6, false, 0)]
    [InlineData(4, true, 0)]
    public void Thac0BonusIsKiriJolithsOrADwarfsReorx(sbyte deity, bool dwarf, int bonus)
        => Assert.Equal(bonus, DeityRules.Thac0Bonus(deity, dwarf));

    [Theory]
    [InlineData(4, 3)]
    [InlineData(6, 0)]
    [InlineData(1, 1)]
    [InlineData(0, 1)]
    public void SpecialListAllowance(sbyte deity, int allowance)
        => Assert.Equal(allowance, DeityRules.SpecialListAllowance(deity));

    [Fact]
    public void OnlyMishakalHealsMoreAndOnlyMajereTurnsBetter()
    {
        Assert.True(DeityRules.HealsBonus(4));
        Assert.False(DeityRules.HealsBonus(2));
        Assert.True(DeityRules.TurnsUndeadBetter(2));
        Assert.False(DeityRules.TurnsUndeadBetter(4));
    }
}

public sealed class KrynnSpellsTests
{
    [Fact]
    public void GiftSpellsKeepTheirNumbersOutsideTheSharedList()
    {
        Assert.Equal(101, (int)Krynn.Core.Spells.KrynnSpells.ProtectionFromEvilRadiusGift);
        Assert.Equal(107, (int)Krynn.Core.Spells.KrynnSpells.BurningHandsGift);
        foreach (var gift in Krynn.Core.Spells.KrynnSpells.All)
        {
            Assert.False(Enum.IsDefined(gift), gift.ToString());
            Assert.NotNull(Krynn.Core.Spells.KrynnSpells.NameOf(gift));
        }
    }

    [Fact]
    public void OrdinarySpellsAreNotKrynnOnly()
    {
        Assert.Null(Krynn.Core.Spells.KrynnSpells.NameOf(ModernGoldBox.Core.Magic.SpellKind.BlessCleric));
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(5, true)]
    [InlineData(6, false)]
    [InlineData(7, true)]
    public void OnlyReorxClericsHaveNoClericSpells(sbyte deity, bool grants) =>
        Assert.Equal(grants, DeityRules.GrantsClericSpells(deity));
}
