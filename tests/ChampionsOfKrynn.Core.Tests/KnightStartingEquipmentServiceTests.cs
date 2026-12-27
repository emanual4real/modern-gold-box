using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class KnightStartingEquipmentServiceTests
{
    [Fact]
    public void InitializesPascalKnightEquipmentAndInsertionOrder()
    {
        var knight = new Character(
            new(
                new(1),
                "Knight",
                Race.Human,
                CharacterClass.Knight,
                0,
                0),
            new(),
            new());

        new KnightStartingEquipmentService().Initialize(
            knight,
            new(20));

        Assert.Equal(
            [36, 37, 18],
            knight.Inventory.Select(item => item.Type.Value));
        Assert.Equal([450, 60, 50], knight.Inventory.Select(item => item.Weight));
        Assert.All(
            knight.Inventory,
            item =>
            {
                Assert.Empty(item.Name);
                Assert.Equal(0, item.Value);
                Assert.Equal(0, item.Quantity);
                Assert.False(item.Equipped);
                Assert.False(item.Cursed);
            });
        Assert.Equal(36, knight.Inventory[0].ThirdNameId);
        Assert.Equal(47, knight.Inventory[0].SecondNameId);
        Assert.Equal(3, knight.Runtime.ItemCount);
    }
}
