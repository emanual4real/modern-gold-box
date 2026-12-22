using ChampionsOfKrynn.Core.Characters;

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

    public bool CannotCarry(Character character, Item item)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(item);
        calculator.Recalculate(character);
        var itemWeight = item.Quantity > 0
            ? checked((long)item.Weight * item.Quantity)
            : item.Weight;
        return character.Runtime.ItemCount > 15 ||
            checked(character.Runtime.Encumbrance + itemWeight) >
                MoneyRules.CarryingCapacity(character);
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

        var half = checked((byte)(item.Quantity / 2));
        if (half == 0)
        {
            return null;
        }

        var split = item.Copy(newItemId, half, equipped: false);
        if (owner.Inventory.Any(existing => existing.Id == newItemId))
        {
            throw new InvalidOperationException(
                $"Item {newItemId.Value} is already in the inventory.");
        }

        item.SetQuantity(checked((byte)(item.Quantity - half)));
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

        var destination = item;
        var quantity = destination.Quantity;
        var removed = 0;
        foreach (var candidate in owner.Inventory.ToArray())
        {
            if (!CanJoin(candidate, destination))
            {
                continue;
            }

            var combined = quantity + candidate.Quantity;
            if (combined <= byte.MaxValue)
            {
                quantity = (byte)combined;
                owner.RemoveItem(candidate.Id);
                removed++;
                continue;
            }

            destination.SetQuantity(byte.MaxValue);
            candidate.SetQuantity(
                checked((byte)(candidate.Quantity -
                    (byte.MaxValue - quantity))));
            destination = candidate;
            quantity = candidate.Quantity;
        }

        destination.SetQuantity(quantity);
        calculator.Recalculate(owner);
        return removed;
    }

    public ItemRemovalAvailability CheckRemoval(
        Item item,
        bool allowPendingScribingLoss = false)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (item.Equipped)
        {
            return ItemRemovalAvailability.MustUnready;
        }

        if (IsReadableScroll(item.Type) &&
            HasPendingScribing(item.Variant) &&
            !allowPendingScribingLoss)
        {
            return ItemRemovalAvailability.PendingScribing;
        }

        return ItemRemovalAvailability.Available;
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

    private static bool IsReadableScroll(ItemTypeId type) =>
        type.Value is 39 or 40;

    private static bool HasPendingScribing(ItemVariant variant) =>
        variant is ScrollData scroll &&
        (scroll.First.Pending ||
            scroll.Second.Pending ||
            scroll.Third.Pending);

    private static bool CanJoin(
        Item candidate,
        Item destination)
    {
        if (ReferenceEquals(candidate, destination) ||
            candidate.Quantity == 0 ||
            // The name parts, not the cached name text, which identification
            // leaves unchanged (viewchar.pas:744-745).
            candidate.FirstNameId != destination.FirstNameId ||
            candidate.SecondNameId != destination.SecondNameId ||
            candidate.ThirdNameId != destination.ThirdNameId ||
            candidate.Type != destination.Type ||
            candidate.Plus != destination.Plus ||
            candidate.SaveBonus != destination.SaveBonus ||
            // PORT DEFECT: user override (2026-12-21). The source also
            // requires equal weight (viewchar.pas:746), which keeps apart
            // otherwise identical stacks from different places. The merged
            // stack keeps the destination's weight and value.
            candidate.Cursed != destination.Cursed)
        {
            return false;
        }

        return candidate.Variant switch
        {
            StandardItemData standard => standard.Charges < 2,
            ScrollData scroll => RawFirstScrollByte(scroll) < 2,
            _ => false,
        };
    }

    private static byte RawFirstScrollByte(ScrollData scroll) =>
        (byte)(scroll.First.Spell.ChampionsNumber |
            (scroll.First.Pending ? 0x80 : 0));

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
