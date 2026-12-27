using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class ItemUseServiceTests
{
    private readonly ItemUseService service =
        new(new ItemInventoryService(
            new CharacterInventoryCalculator(
                new BaseItemCatalog([]))));

    [Fact]
    public void ScrollRemovesLastMatchingSpellAndKeepsScroll()
    {
        var owner = CreateCharacter();
        var scroll = CreateItem(3, type: 39);
        scroll.ReplaceVariant(
            new ScrollData(
                new(new(SpellKind.ProtectionFromGoodCleric), true),
                new(new(SpellKind.ProtectionFromGoodCleric), false),
                new(new(SpellKind.BurningHands), false)));
        owner.AddItem(scroll);

        var result = service.CompleteSuccessfulUse(
            owner,
            scroll,
            new(SpellKind.ProtectionFromGoodCleric));

        Assert.Equal(ItemUseResult.Consumed, result);
        var data = Assert.IsType<ScrollData>(scroll.Variant);
        Assert.Equal(7, data.First.Spell.ChampionsNumber);
        Assert.Equal(0, data.Second.Spell.ChampionsNumber);
        Assert.Equal(9, data.Third.Spell.ChampionsNumber);
        Assert.Single(owner.Inventory);
    }

    [Fact]
    public void EmptyScrollIsRemoved()
    {
        var owner = CreateCharacter();
        var scroll = CreateItem(3, type: 40);
        scroll.ReplaceVariant(
            new ScrollData(
                new(new(SpellKind.ProtectionFromGoodCleric), false),
                new(new(0), false),
                new(new(0), false)));
        owner.AddItem(scroll);

        var result = service.CompleteSuccessfulUse(
            owner,
            scroll,
            new(SpellKind.ProtectionFromGoodCleric));

        Assert.Equal(ItemUseResult.Removed, result);
        Assert.Empty(owner.Inventory);
    }

    [Fact]
    public void ChargedStackSpendsQuantityBeforeCharges()
    {
        var owner = CreateCharacter();
        var item = CreateItem(3, quantity: 2, charges: 2);
        owner.AddItem(item);

        var first = service.CompleteSuccessfulUse(owner, item, new(0));
        var second = service.CompleteSuccessfulUse(owner, item, new(0));

        Assert.Equal(ItemUseResult.Consumed, first);
        Assert.Equal(ItemUseResult.Consumed, second);
        Assert.Equal(1, item.Quantity);
        Assert.Equal(
            1,
            Assert.IsType<StandardItemData>(item.Variant).Charges);
        Assert.Single(owner.Inventory);
    }

    [Fact]
    public void FinalChargeRemovesItem()
    {
        var owner = CreateCharacter();
        var item = CreateItem(3, quantity: 1, charges: 1);
        owner.AddItem(item);

        var result = service.CompleteSuccessfulUse(owner, item, new(0));

        Assert.Equal(ItemUseResult.Removed, result);
        Assert.Empty(owner.Inventory);
    }

    [Fact]
    public void MissingScrollSpellAndUnchargedItemRemainUnchanged()
    {
        var owner = CreateCharacter();
        var scroll = CreateItem(3, type: 39);
        scroll.ReplaceVariant(
            new ScrollData(
                new(new(SpellKind.ProtectionFromGoodCleric), false),
                new(new(0), false),
                new(new(0), false)));
        var uncharged = CreateItem(4, charges: 0);
        owner.AddItem(scroll);
        owner.AddItem(uncharged);

        Assert.Equal(
            ItemUseResult.Unchanged,
            service.CompleteSuccessfulUse(
                owner,
                scroll,
                new(SpellKind.ResistCold)));
        Assert.Equal(
            ItemUseResult.Unchanged,
            service.CompleteSuccessfulUse(
                owner,
                uncharged,
                new(0)));
        Assert.Equal(2, owner.Inventory.Count);
    }

    private static Character CreateCharacter() =>
        new(
            new(
                new(1),
                "User",
                Race.Human,
                CharacterClass.Fighter,
                0,
                0),
            new(),
            new());

    private static Item CreateItem(
        int id,
        byte type = 1,
        byte quantity = 1,
        byte charges = 1) =>
        new(
            new(id),
            $"Item {id}",
            new(type),
            new StandardItemData(charges, 0, 0))
        {
            Quantity = quantity,
        };
}
