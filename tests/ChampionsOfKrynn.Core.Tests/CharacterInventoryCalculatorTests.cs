using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CharacterInventoryCalculatorTests
{
    [Fact]
    public void RebuildsItemCountHandsCoinAndEquippedWeight()
    {
        var character = CreateCharacter();
        var sword = CreateItem(3, 4, quantity: 1);
        var ammo = CreateItem(4, 2, quantity: 3);
        sword.Equipped = true;
        ammo.Equipped = true;
        character.AddItem(sword);
        character.AddItem(ammo);
        character.Money = new(
            Silver: 99,
            Copper: 2,
            Bronze: 3,
            Platinum: 4,
            Steel: 5,
            Gems: 6,
            Jewelry: 7);
        var calculator = new CharacterInventoryCalculator(
            new(
            [
                new(new(3), Definition(hands: 2)),
                new(new(4), Definition(hands: 1)),
            ]));

        var equippedWeight = calculator.Recalculate(character);

        Assert.Equal(2, character.Runtime.ItemCount);
        Assert.Equal(3, character.Runtime.HandsEquipped);
        Assert.Equal(10, equippedWeight);
        Assert.Equal(
            37,
            character.Runtime.Encumbrance);
    }

    [Fact]
    public void ZeroQuantityUsesSingleItemWeightLikePascal()
    {
        var character = CreateCharacter();
        character.AddItem(CreateItem(3, 9, quantity: 0));
        var calculator = new CharacterInventoryCalculator(
            new(
            [
                new(new(3), Definition(hands: 0)),
            ]));

        calculator.Recalculate(character);

        Assert.Equal(9, character.Runtime.Encumbrance);
    }

    [Fact]
    public void EquippedUnknownItemDefinitionFailsExplicitly()
    {
        var character = CreateCharacter();
        var item = CreateItem(3, 4, quantity: 1);
        item.Equipped = true;
        character.AddItem(item);

        Assert.Throws<InvalidOperationException>(
            () => new CharacterInventoryCalculator(
                new BaseItemCatalog([]))
                .Recalculate(character));
    }

    private static Character CreateCharacter() =>
        new(
            new(
                new(1),
                "Inventory",
                Race.Human,
                CharacterClass.Fighter,
                0,
                0),
            new(),
            new());

    private static Item CreateItem(
        byte type,
        ushort weight,
        byte quantity) =>
        new(
            new(type),
            $"Item {type}",
            new(type),
            new StandardItemData(0, new(0), 0))
        {
            Weight = weight,
            Quantity = quantity,
        };

    private static BaseItemDefinition Definition(byte hands) =>
        new(
            0, hands, 0, 0, 0, 0, 0, 0,
            0, 0, 0, 0, 0, 0, 0);
}
