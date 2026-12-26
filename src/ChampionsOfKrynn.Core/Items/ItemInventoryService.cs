using ChampionsOfKrynn.Core.Characters;
using ModernGoldBox.Core.Items;

namespace ChampionsOfKrynn.Core.Items;

public sealed class ItemInventoryService
{
    private readonly CharacterInventoryCalculator calculator;

    public ItemInventoryService(
        CharacterInventoryCalculator calculator)
    {
        this.calculator = calculator ??
            throw new ArgumentNullException(nameof(calculator));
    }

    /// <param name="mayStack">A matching stack lets the item pass the 15-item limit; only buying in the shop does this.</param>
    // DECIDED (user, 2026-12-24; VC-5): CoK's CannotCarryItem (viewchar.pas:1068-1084) always counts the item against the 15; this
    // is DKK's (viewchar.pas:1082-1110 there, DKK shop.pas:90).
    public bool CannotCarry(Character character, Item item, bool mayStack = false)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(item);
        calculator.Recalculate(character);
        return ItemStackRules.CannotCarry(
            character.Runtime.ItemCount,
            mayStack && ItemStackRules.JoinsCarriedStack(character.Inventory, item),
            character.Runtime.Encumbrance,
            MoneyRules.CarryingCapacity(character),
            item);
    }

    public Item AddCopy(Character owner, Item item)
    {
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(item);
        var copy = item.Copy(
            AllocateItemId(owner, item.Id),
            item.Quantity,
            item.Equipped);
        owner.AddItem(copy);
        return copy;
    }

    public bool TryTransfer(
        Character source,
        Character target,
        Item item)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(item);
        if (!source.Inventory.Contains(item) ||
            CannotCarry(target, item))
        {
            return false;
        }

        if (ReferenceEquals(source, target))
        {
            var sameCharacterCopy = item.Copy(
                item.Id,
                item.Quantity,
                item.Equipped);
            source.RemoveItem(item.Id);
            source.AddItem(sameCharacterCopy);
            calculator.Recalculate(source);
            return true;
        }

        AddCopy(target, item);
        if (!source.RemoveItem(item.Id))
        {
            throw new InvalidOperationException(
                $"Item {item.Id.Value} disappeared during transfer.");
        }

        calculator.Recalculate(source);
        calculator.Recalculate(target);
        return true;
    }

    public Item? TryHalve(
        Character owner,
        Item item,
        ItemId newItemId)
    {
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(item);
        if (!owner.Inventory.Contains(item))
        {
            return null;
        }

        if (item.Quantity / 2 == 0)
        {
            return null;
        }

        if (owner.Inventory.Any(existing => existing.Id == newItemId))
        {
            throw new InvalidOperationException(
                $"Item {newItemId.Value} is already in the inventory.");
        }

        var half = ItemStackRules.TakeHalf(item);
        var split = item.Copy(newItemId, half, equipped: false);
        owner.InsertItemAfter(item.Id, split);
        calculator.Recalculate(owner);
        return split;
    }

    public int JoinStacks(Character owner, Item item)
    {
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(item);
        if (!owner.Inventory.Contains(item))
        {
            throw new ArgumentException(
                "The item is not in the character inventory.",
                nameof(item));
        }

        var removed = ItemStackRules.Join(owner.Inventory.ToArray(), item, joined => owner.RemoveItem(joined.Id));
        calculator.Recalculate(owner);
        return removed;
    }

    public ItemRemovalAvailability CheckRemoval(
        Item item,
        bool allowPendingScribingLoss = false)
    {
        ArgumentNullException.ThrowIfNull(item);
        var availability = ItemStackRules.CheckRemoval(item, item.Type.Value is 39 or 40);
        return availability == ItemRemovalAvailability.PendingScribing && allowPendingScribingLoss
            ? ItemRemovalAvailability.Available
            : availability;
    }

    public bool TryRemove(Character owner, Item item)
    {
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(item);
        if (!owner.Inventory.Contains(item) ||
            !owner.RemoveItem(item.Id))
        {
            return false;
        }

        calculator.Recalculate(owner);
        return true;
    }

    private static ItemId AllocateItemId(
        Character owner,
        ItemId preferred)
    {
        if (!owner.Inventory.Any(item => item.Id == preferred))
        {
            return preferred;
        }

        var value = 0;
        while (owner.Inventory.Any(item => item.Id.Value == value))
        {
            value = checked(value + 1);
        }

        return new(value);
    }
}
