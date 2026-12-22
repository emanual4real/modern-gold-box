using ModernGoldBox.Engine.Magic;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Formats.Items;

namespace ChampionsOfKrynn.Formats.Tests;

public sealed class ItemDisplayNameServiceTests
{
    [Fact]
    public void ScrollSpellCountDoesNotDuplicateItemQuantity()
    {
        var item = new Item(
            new(1),
            "Stale",
            new(40),
            new ScrollData(
                new(new(SpellKind.BurningHands), false),
                new(new(0), false),
                new(new(0), false)),
            100,
            40,
            120)
        {
            Quantity = 1,
        };

        Assert.Equal(
            "Red MU Scroll 1 Spell",
            ItemDisplayNameService.Format(item));
    }

    [Theory]
    [InlineData(0, "Long Sword")]
    [InlineData(1, "1 Long Sword")]
    [InlineData(2, "2 Long Swords")]
    public void FormatsIdentifiedQuantityAndSourcePlural(
        byte quantity,
        string expected)
    {
        var item = new Item(
            new(1),
            "Stale name",
            new(18),
            new StandardItemData(0, 0, 0),
            firstNameId: 18)
        {
            Quantity = quantity,
        };

        Assert.Equal(
            expected,
            ItemDisplayNameService.Format(item));
    }

    [Fact]
    public void OmitsUnidentifiedComponentsAndPrefixesMagicInventoryText()
    {
        var item = new Item(
            new(1),
            "Stale",
            new(18),
            new StandardItemData(0, 0, 0),
            firstNameId: 18)
        {
            Plus = 1,
            Equipped = true,
            UnidentifiedMask = 0x04,
        };

        Assert.Equal(
            string.Empty,
            ItemDisplayNameService.Format(item));
        var identified = new Item(
            new(2),
            "Stale",
            new(18),
            new StandardItemData(0, 0, 0),
            firstNameId: 18)
        {
            Plus = 1,
            Equipped = true,
            Quantity = 2,
        };
        Assert.Equal(
            "Yes  * 2 Long Swords",
            ItemDisplayNameService.Format(
                identified,
                detectMagic: true,
                inventoryView: true));
    }
}
