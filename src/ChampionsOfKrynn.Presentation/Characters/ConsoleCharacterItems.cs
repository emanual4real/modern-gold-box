using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;

namespace ChampionsOfKrynn.Presentation.Characters;

public sealed class ConsoleCharacterItems(Func<BaseItemCatalog>? loadCatalog)
{
    public bool Run(Character character, TextReader input, TextWriter output)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(output);
        if (character.Inventory.Count == 0)
        {
            output.WriteLine("This character has no items.");
            return false;
        }

        BaseItemCatalog? catalog = null;
        var statsRecalculated = false;
        while (true)
        {
            output.WriteLine("Items:");
            for (var index = 0; index < character.Inventory.Count; index++)
            {
                var item = character.Inventory[index];
                var quantity = item.Quantity > 1 ? $" x{item.Quantity}" : string.Empty;
                output.WriteLine($"  {index + 1}: {item.Name}{quantity}{(item.Equipped ? " [ready]" : "")}");
            }
            output.Write("R to ready/unready, or Enter to return: ");
            var action = input.ReadLine()?.Trim();
            if (string.IsNullOrEmpty(action) || action.Equals("E", StringComparison.OrdinalIgnoreCase))
                return statsRecalculated;
            if (!action.Equals("R", StringComparison.OrdinalIgnoreCase))
            {
                output.WriteLine("Choose R or Enter.");
                continue;
            }

            output.Write("Item number, or Enter to cancel: ");
            var response = input.ReadLine()?.Trim();
            if (response is null) return statsRecalculated;
            if (response.Length == 0) continue;
            if (!int.TryParse(response, out var selected) || selected < 1 || selected > character.Inventory.Count)
            {
                output.WriteLine("Choose a listed item.");
                continue;
            }

            var itemToToggle = character.Inventory[selected - 1];
            if (itemToToggle.Equipped && itemToToggle.Cursed)
            {
                output.WriteLine("It's cursed.");
                continue;
            }
            if (HasUnimplementedReadyEffect(itemToToggle))
            {
                output.WriteLine("Cannot change readiness: this item's special effect is not implemented.");
                continue;
            }
            if (loadCatalog is null)
            {
                output.WriteLine("Ready/unready requires an ITEMS file; restart with --items-file <path>.");
                continue;
            }
            try
            {
                catalog ??= loadCatalog();
                statsRecalculated = Toggle(character, itemToToggle, catalog, output);
            }
            catch (Exception exception) when (
                exception is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
            {
                statsRecalculated = false;
                output.WriteLine($"Could not load item definitions: {exception.Message}");
            }
        }
    }

    internal static void WriteEquipmentEstimate(Character character, TextWriter output)
    {
        var armor = character.Runtime.FrontArmorClass
            ?? throw new InvalidOperationException("Equipment armor class has not been recalculated.");
        var thac0 = character.Runtime.AdjustedThac0
            ?? throw new InvalidOperationException("Equipment THAC0 has not been recalculated.");
        var movement = character.Runtime.CurrentMovement
            ?? throw new InvalidOperationException("Equipment movement has not been recalculated.");
        output.WriteLine($"Equipment estimate (partial): AC {armor} | THAC0 {60 - thac0} | Movement {movement}");
    }

    private static bool Toggle(Character character, Item item, BaseItemCatalog catalog, TextWriter output)
    {
        if (!item.Equipped && character.Runtime.ClassMask == 0)
        {
            output.WriteLine("Cannot ready item: the character's class mask is unavailable.");
            return false;
        }

        var oldEquipped = item.Equipped;
        var recalculation = new EquipmentRecalculationService(catalog);
        try
        {
            catalog.Require(item.Type);
            foreach (var equipped in character.Inventory.Where(current => current.Equipped))
                catalog.Require(equipped.Type);

            var result = new EquipmentCommand(catalog).Toggle(character, item);
            if (!result.Succeeded)
            {
                output.WriteLine(result.Failure switch
                {
                    EquipmentToggleFailure.Cursed => "It's cursed.",
                    EquipmentToggleFailure.WrongClass => "Wrong class.",
                    EquipmentToggleFailure.SlotOccupied => "That equipment slot is already occupied.",
                    EquipmentToggleFailure.HandsFull => "Your hands are full.",
                    EquipmentToggleFailure.WrongMagicalOrder => "Wrong magical order.",
                    EquipmentToggleFailure.KenderOnly => "Usable only by kender.",
                    EquipmentToggleFailure.UnsupportedSpecialEffect => "This item's special effect is not implemented.",
                    _ => throw new InvalidOperationException($"Unexpected equipment failure: {result.Failure}."),
                });
                return false;
            }

            recalculation.Recalculate(character);
            output.WriteLine($"{item.Name} {(result.Equipped ? "readied" : "unreadied")}. Save the party or remove the character to retain changes.");
            WriteEquipmentEstimate(character, output);
            return true;
        }
        catch (Exception exception) when (exception is InvalidOperationException or ArgumentException or OverflowException)
        {
            var changed = item.Equipped != oldEquipped;
            item.Equipped = oldEquipped;
            if (changed)
            {
                try
                {
                    recalculation.Recalculate(character);
                }
                catch (Exception restoreException) when (
                    restoreException is InvalidOperationException or ArgumentException or OverflowException)
                {
                    output.WriteLine($"Equipment state could not be recalculated after rollback: {restoreException.Message}");
                }
            }
            output.WriteLine($"Could not change readiness: {exception.Message}");
            return false;
        }
    }

    private static bool HasUnimplementedReadyEffect(Item item) =>
        item.Variant switch
        {
            StandardItemData standard => (standard.Special & 0x80) != 0,
            ScrollData scroll => scroll.Third.Pending,
            _ => throw new InvalidOperationException($"Unsupported item variant {item.Variant.GetType().Name}."),
        };
}
