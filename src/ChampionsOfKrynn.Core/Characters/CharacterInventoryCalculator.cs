using ChampionsOfKrynn.Core.Items;

namespace ChampionsOfKrynn.Core.Characters;

public sealed class CharacterInventoryCalculator
{
    private readonly BaseItemCatalog baseItems;

    public CharacterInventoryCalculator(
        BaseItemCatalog baseItems)
    {
        this.baseItems = baseItems ??
            throw new ArgumentNullException(nameof(baseItems));
    }

    public ushort Recalculate(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);
        var itemWeight = 0L;
        var equippedWeight = 0L;
        var hands = 0;
        foreach (var item in character.Inventory)
        {
            var weight = item.Quantity > 0
                ? checked(item.Weight * item.Quantity)
                : item.Weight;
            itemWeight = checked(itemWeight + weight);
            if (!item.Equipped)
            {
                continue;
            }

            equippedWeight = checked(equippedWeight + weight);
            hands = checked(
                hands +
                baseItems.Require(item.Type).Hands);
        }

        character.Runtime.ItemCount = checked(
            (byte)character.Inventory.Count);
        character.Runtime.HandsEquipped = checked((byte)hands);
        character.Runtime.Encumbrance = checked((ushort)(
            itemWeight +
            character.Money.Copper +
            character.Money.Bronze +
            character.Money.Platinum +
            character.Money.Steel +
            character.Money.Gems +
            character.Money.Jewelry));
        return checked((ushort)equippedWeight);
    }
}
