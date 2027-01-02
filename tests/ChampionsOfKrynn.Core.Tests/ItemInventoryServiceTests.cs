using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Items;
using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using Item = ChampionsOfKrynn.Core.Items.Item;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class ItemInventoryServiceTests
{
    private readonly ItemInventoryService service =
        new(new(new BaseItemCatalog(
        [
            new(new(1), Definition(hands: 1)),
        ])));

    [Fact]
    public void CannotCarryUsesItemCapAndQuantityWeight()
    {
        var full = CreateCharacter(1);
        for (var index = 0; index < 16; index++)
        {
            full.AddItem(CreateItem(index + 1, weight: 0));
        }

        var overloaded = CreateCharacter(2);
        overloaded.AddItem(CreateItem(20, weight: 1400));

        Assert.True(
            service.CannotCarry(full, CreateItem(30, weight: 1)));
        Assert.False(
            service.CannotCarry(
                overloaded,
                CreateItem(31, weight: 100)));
        Assert.True(
            service.CannotCarry(
                overloaded,
                CreateItem(32, weight: 51, quantity: 2)));
    }

    [Fact]
    public void TransfersCopyAndRecalculatesBothInventories()
    {
        var source = CreateCharacter(1);
        var target = CreateCharacter(2);
        var item = CreateItem(3, weight: 100, quantity: 2);
        item.Equipped = true;
        source.AddItem(item);

        var transferred = service.TryTransfer(source, target, item);

        Assert.True(transferred);
        Assert.Empty(source.Inventory);
        var copy = Assert.Single(target.Inventory);
        Assert.NotSame(item, copy);
        Assert.True(copy.Equipped);
        Assert.Equal(2, copy.Quantity);
        Assert.Equal(0, source.Runtime.ItemCount);
        Assert.Equal(1, target.Runtime.ItemCount);
        Assert.Equal(200, target.Runtime.Encumbrance);
    }

    [Fact]
    public void AddCopyAppendsPascalRecordCopy()
    {
        var owner = CreateCharacter(1);
        var item = CreateItem(3, weight: 10, quantity: 2);
        item.Equipped = true;

        var copy = service.AddCopy(owner, item);

        Assert.Same(copy, owner.Inventory.Single());
        Assert.NotSame(item, copy);
        Assert.Equal(item.Name, copy.Name);
        Assert.Equal(item.Weight, copy.Weight);
        Assert.Equal(item.Quantity, copy.Quantity);
        Assert.True(copy.Equipped);
    }

    [Fact]
    public void TransferAllocatesLocalIdWhenTargetAlreadyUsesSourceId()
    {
        var source = CreateCharacter(1);
        var target = CreateCharacter(2);
        var item = CreateItem(3);
        source.AddItem(item);
        target.AddItem(CreateItem(3));

        var transferred = service.TryTransfer(source, target, item);

        Assert.True(transferred);
        Assert.Equal(2, target.Inventory.Count);
        Assert.Equal([3, 0], target.Inventory.Select(value => value.Id.Value));
    }

    [Fact]
    public void RefusesTransferWhenTargetCannotCarryWithoutMutation()
    {
        var source = CreateCharacter(1);
        var target = CreateCharacter(2);
        var item = CreateItem(3, weight: 1);
        source.AddItem(item);
        target.AddItem(CreateItem(4, weight: 1500));

        var transferred = service.TryTransfer(source, target, item);

        Assert.False(transferred);
        Assert.Same(item, Assert.Single(source.Inventory));
        Assert.Single(target.Inventory);
    }

    [Fact]
    public void SameCharacterTransferMovesCopyToEnd()
    {
        var character = CreateCharacter(1);
        var item = CreateItem(3);
        var following = CreateItem(4);
        character.AddItem(item);
        character.AddItem(following);

        var transferred = service.TryTransfer(character, character, item);

        Assert.True(transferred);
        Assert.Equal(
            [4, 3],
            character.Inventory.Select(candidate => candidate.Id.Value));
        Assert.NotSame(item, character.Inventory[1]);
    }

    [Fact]
    public void HalvesQuantityIntoUnreadiedFollowingStack()
    {
        var owner = CreateCharacter(1);
        var stack = CreateItem(3, weight: 10, quantity: 5);
        stack.Equipped = true;
        var following = CreateItem(4);
        owner.AddItem(stack);
        owner.AddItem(following);

        var split = service.TryHalve(owner, stack, new(5));

        Assert.NotNull(split);
        Assert.Equal(3, stack.Quantity);
        Assert.True(stack.Equipped);
        Assert.Equal(2, split.Quantity);
        Assert.False(split.Equipped);
        Assert.Equal(
            [3, 5, 4],
            owner.Inventory.Select(item => item.Id.Value));
        Assert.Equal(3, owner.Runtime.ItemCount);
    }

    [Fact]
    public void CannotHalveQuantityBelowTwo()
    {
        var owner = CreateCharacter(1);
        var stack = CreateItem(3, quantity: 1);
        owner.AddItem(stack);

        var split = service.TryHalve(owner, stack, new(4));

        Assert.Null(split);
        Assert.Single(owner.Inventory);
        Assert.Equal(1, stack.Quantity);
    }

    [Fact]
    public void JoinsMatchingStacksUsingPascalIdentityFields()
    {
        var owner = CreateCharacter(1);
        var destination = CreateItem(
            3,
            name: "Stack",
            weight: 10,
            quantity: 4,
            plus: 1,
            saveBonus: 2,
            charges: 5);
        var matching = CreateItem(
            4,
            name: "Stack",
            weight: 10,
            quantity: 3,
            plus: 1,
            saveBonus: 2,
            charges: 1);
        var nonMatching = CreateItem(
            5,
            name: "Stack",
            weight: 10,
            quantity: 2,
            plus: 1,
            saveBonus: 3,
            charges: 1);
        var charged = CreateItem(
            6,
            name: "Stack",
            weight: 10,
            quantity: 2,
            plus: 1,
            saveBonus: 2,
            charges: 2);
        owner.AddItem(destination);
        owner.AddItem(matching);
        owner.AddItem(nonMatching);
        owner.AddItem(charged);

        var removed = service.JoinStacks(owner, destination);

        Assert.Equal(1, removed);
        Assert.Equal(7, destination.Quantity);
        Assert.Equal([3, 5, 6], owner.Inventory.Select(item => item.Id.Value));
    }

    [Fact]
    public void JoinComparesNamePartsNotTheCachedNameText()
    {
        // viewchar.pas:744-745.
        var owner = CreateCharacter(1);
        var destination = Arrows(3, "10 Arrows", 111, 10);
        var sameParts = Arrows(4, "10 Arrows +1", 111, 20);
        var otherParts = Arrows(5, "10 Arrows", 112, 5);
        owner.AddItem(destination);
        owner.AddItem(sameParts);
        owner.AddItem(otherParts);

        Assert.Equal(1, service.JoinStacks(owner, destination));
        Assert.Equal(30, destination.Quantity);
        Assert.Equal([3, 5], owner.Inventory.Select(item => item.Id.Value));

        static Item Arrows(int id, string name, byte second, byte quantity) =>
            new(
                new(id),
                name,
                new(30),
                new StandardItemData(0, 0, 0),
                secondNameId: second,
                thirdNameId: 30)
            {
                Plus = 1,
                Weight = 4,
                Quantity = quantity,
            };
    }

    [Fact]
    public void JoinIgnoresWeightAndKeepsTheDestinationsWeight()
    {
        // User decision 2026-12-21, replacing viewchar.pas:746.
        var owner = CreateCharacter(1);
        var destination = CreateItem(3, name: "Stack", weight: 3, quantity: 50);
        var heavier = CreateItem(4, name: "Stack", weight: 4, quantity: 10);
        owner.AddItem(destination);
        owner.AddItem(heavier);

        Assert.Equal(1, service.JoinStacks(owner, destination));
        Assert.Equal(60, destination.Quantity);
        Assert.Equal(3, destination.Weight);
    }

    [Fact]
    public void JoinCarriesOverflowIntoTheNextMatchingStack()
    {
        var owner = CreateCharacter(1);
        var destination = CreateItem(3, name: "Stack", quantity: 250);
        var overflow = CreateItem(4, name: "Stack", quantity: 10);
        var later = CreateItem(5, name: "Stack", quantity: 3);
        owner.AddItem(destination);
        owner.AddItem(overflow);
        owner.AddItem(later);

        var removed = service.JoinStacks(owner, destination);

        Assert.Equal(1, removed);
        Assert.Equal(byte.MaxValue, destination.Quantity);
        Assert.Equal(8, overflow.Quantity);
        Assert.Equal([3, 4], owner.Inventory.Select(item => item.Id.Value));
    }

    [Fact]
    public void RemovalRequiresUnequipAndPendingScribingConfirmation()
    {
        var equipped = CreateItem(3);
        equipped.Equipped = true;
        var scroll = CreateItem(39, type: 39);
        scroll.ReplaceVariant(
            new ScrollData(
                new(new(SpellKind.BlessCleric), true),
                new(new(0), false),
                new(new(0), false)));

        Assert.Equal(
            ItemRemovalAvailability.MustUnready,
            service.CheckRemoval(equipped));
        Assert.Equal(
            ItemRemovalAvailability.PendingScribing,
            service.CheckRemoval(scroll));
        Assert.Equal(
            ItemRemovalAvailability.Available,
            service.CheckRemoval(
                scroll,
                allowPendingScribingLoss: true));
        Assert.Equal(
            ItemRemovalAvailability.Available,
            service.CheckRemoval(CreateItem(41)));
    }

    [Fact]
    public void RemovesOwnedItemAndRecalculatesState()
    {
        var owner = CreateCharacter(1);
        var item = CreateItem(3, weight: 50);
        owner.AddItem(item);
        service.CannotCarry(owner, item);

        var removed = service.TryRemove(owner, item);

        Assert.True(removed);
        Assert.Empty(owner.Inventory);
        Assert.Equal(0, owner.Runtime.ItemCount);
        Assert.Equal(0, owner.Runtime.Encumbrance);
        Assert.False(service.TryRemove(owner, item));
    }

    private static Character CreateCharacter(byte id)
    {
        var character = new Character(
            new(
                new(id),
                $"Character {id}",
                Race.Human,
                CharacterClass.Fighter,
                0,
                0),
            new(),
            new());
        character.Abilities[Ability.Strength] = new(10, 0);
        return character;
    }

    private static Item CreateItem(
        int id,
        byte type = 1,
        string? name = null,
        ushort weight = 1,
        byte quantity = 0,
        sbyte plus = 0,
        sbyte saveBonus = 0,
        byte charges = 0)
    {
        var item = new Item(
            new(id),
            name ?? $"Item {id}",
            new(type),
            new StandardItemData(0, 0, 0))
        {
            Plus = plus,
            SaveBonus = saveBonus,
            Weight = weight,
            Quantity = quantity,
        };
        item.ReplaceVariant(
            new StandardItemData(charges, 0, 0));
        return item;
    }

    private static BaseItemDefinition Definition(byte hands) =>
        new(
            0,
            hands,
            0, 0, 0, 0, 0, 0,
            0, 0, 0, 0, 0,
            0,
            0);
}
