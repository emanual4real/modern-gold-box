using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class ArmorAdjustmentsTests
{
    [Fact]
    public void IgnoresDescriptionsWithoutArmorFlag()
    {
        var adjustments = new ArmorAdjustments();
        var runtime = new CharacterRuntimeState();

        adjustments.Add(
            runtime,
            CreateItem(plus: 3, save: 2),
            Definition(2, 5));

        Assert.All(adjustments.Values, value => Assert.Equal(0, value));
        Assert.Equal(0, runtime.SaveBonus);
    }

    [Fact]
    public void ShieldSetsShieldSlot()
    {
        var adjustments = new ArmorAdjustments();

        adjustments.Add(
            new(),
            CreateItem(plus: 2),
            Definition(1, 0x84));

        Assert.Equal(6, adjustments.Values[1]);
    }

    [Fact]
    public void AcZeroItemsAccumulateAndRingsKeepBest()
    {
        var adjustments = new ArmorAdjustments();
        var runtime = new CharacterRuntimeState();
        adjustments.Add(
            runtime,
            CreateItem(plus: 2, save: 1),
            Definition(3, 0x80));
        adjustments.Add(
            runtime,
            CreateItem(plus: 3, save: 2),
            Definition(3, 0x80));
        adjustments.Add(
            runtime,
            CreateItem(plus: 2),
            Definition(9, 0x80));
        adjustments.Add(
            runtime,
            CreateItem(plus: 4),
            Definition(9, 0x80));

        Assert.Equal(5, adjustments.Values[2]);
        Assert.Equal(4, adjustments.Values[3]);
        Assert.Equal(3, runtime.SaveBonus);
    }

    [Fact]
    public void KeepsBestArmorAndMarksNewMagicalBodyOnly()
    {
        var adjustments = new ArmorAdjustments();
        var runtime = new CharacterRuntimeState();
        adjustments.Add(
            runtime,
            CreateItem(plus: 1),
            Definition(3, 0x83));
        adjustments.Add(
            runtime,
            CreateItem(plus: 2),
            Definition(2, 0x83));
        adjustments.Add(
            runtime,
            CreateItem(plus: 4),
            Definition(3, 0x83));

        Assert.Equal(7, adjustments.Values[4]);
        Assert.True(adjustments.IsMagicBody);
    }

    private static Item CreateItem(
        sbyte plus = 0,
        sbyte save = 0) =>
        new(
            new(1),
            "Armor",
            new(1),
            new StandardItemData(0, new(0), 0))
        {
            Plus = plus,
            SaveBonus = save,
        };

    private static BaseItemDefinition Definition(
        byte slot,
        byte description) =>
        new(
            slot, 0, 0, 0, 0, 0,
            description,
            0, 0, 0, 0, 0, 0, 0, 0);
}
