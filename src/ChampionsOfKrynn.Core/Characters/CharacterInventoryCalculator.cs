using ChampionsOfKrynn.Core.Items;
using ModernGoldBox.Core.Items;
using Item = ChampionsOfKrynn.Core.Items.Item;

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
        character.Runtime.ClearEquipped();
        foreach (var item in character.Inventory)
        {
            var weight = ItemStackRules.StackWeight(item);
            itemWeight = checked(itemWeight + weight);
            if (!item.Equipped)
            {
                continue;
            }

            equippedWeight = checked(equippedWeight + weight);
            var definition = baseItems.Require(item.Type);
            hands = checked(hands + definition.Hands);
            switch (definition.Slot)
            {
                case <= 8:
                    character.Runtime.SetEquipped(
                        definition.Slot,
                        item);
                    break;
                case 9 when character.Runtime.Equipped[9] is null:
                    character.Runtime.SetEquipped(9, item);
                    break;
                case 9 when character.Runtime.Equipped[10] is null:
                    character.Runtime.SetEquipped(10, item);
                    break;
            }

            if (item.Type.Value == 30)
            {
                character.Runtime.SetEquipped(11, item);
            }

            if (item.Type.Value == 12)
            {
                character.Runtime.SetEquipped(12, item);
            }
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
