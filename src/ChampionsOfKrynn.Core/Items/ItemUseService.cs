using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Items;

public sealed class ItemUseService
{
    private readonly ItemInventoryService inventory;

    public ItemUseService(ItemInventoryService inventory)
    {
        this.inventory = inventory ??
            throw new ArgumentNullException(nameof(inventory));
    }

    public ItemUseResult CompleteSuccessfulUse(
        Character owner,
        Item item,
        SpellId spell)
    {
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(item);
        if (!owner.Inventory.Contains(item))
        {
            throw new ArgumentException(
                "The item is not in the character inventory.",
                nameof(item));
        }

        if (item.Type.Value is 39 or 40)
        {
            return CompleteScrollUse(owner, item, spell);
        }

        if (item.Variant is not StandardItemData standard ||
            standard.Charges == 0)
        {
            return ItemUseResult.Unchanged;
        }

        if (item.Quantity > 1)
        {
            item.SetQuantity(checked((byte)(item.Quantity - 1)));
            return ItemUseResult.Consumed;
        }

        if (standard.Charges > 1)
        {
            item.ReplaceVariant(
                standard with { Charges = (byte)(standard.Charges - 1) });
            return ItemUseResult.Consumed;
        }

        inventory.TryRemove(owner, item);
        return ItemUseResult.Removed;
    }

    private static ScrollData? RemoveLastMatchingSpell(
        ScrollData scroll,
        SpellId spell)
    {
        if (scroll.Third.Spell == spell)
        {
            return scroll with
            {
                Third = new(new(0), false),
            };
        }

        if (scroll.Second.Spell == spell)
        {
            return scroll with
            {
                Second = new(new(0), false),
            };
        }

        if (scroll.First.Spell == spell)
        {
            return scroll with
            {
                First = new(new(0), false),
            };
        }

        return null;
    }

    internal static ItemUseResult CompleteScrollUse(
        Character owner,
        Item item,
        SpellId spell)
    {
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(item);
        if (item.Variant is not ScrollData scroll)
        {
            throw new InvalidOperationException(
                "A readable scroll requires scroll spell data.");
        }

        var updated = RemoveLastMatchingSpell(scroll, spell);
        if (updated is null)
        {
            return ItemUseResult.Unchanged;
        }

        item.ReplaceVariant(updated);
        if (!item.ConsumeScrollNameId())
        {
            return ItemUseResult.Consumed;
        }

        owner.RemoveItem(item.Id);
        return ItemUseResult.Removed;
    }
}
