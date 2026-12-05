using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Combat;

public static class SpiritualHammerService
{
    public static Item? EnsureItem(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);
        var existing = character.Inventory.FirstOrDefault(item =>
            item.Type == KnownItemTypes.SpiritualHammer &&
            item.ThirdNameId == 121);
        if (existing is null &&
            character.Inventory.Count < 16)
        {
            var allocatedId = Enumerable
                .Range(1, byte.MaxValue)
                .Select(value => (byte)value)
                .FirstOrDefault(candidate =>
                    character.Inventory.All(
                        item => item.Id.Value != candidate));
            if (allocatedId != 0)
            {
                existing = new Item(
                    new(allocatedId),
                    "Spiritual Hammer",
                    KnownItemTypes.SpiritualHammer,
                    new StandardItemData(
                        0,
                        KnownEffectIds.SpiritualHammer,
                        0x80),
                    secondNameId: 6,
                    thirdNameId: 121)
                {
                    Plus = 1,
                    Quantity = 1,
                };
                character.AddItem(existing);
                // SOURCE DEFECT: the Pascal search advances past the newly
                // appended hammer, so item is nil at the ready check.
                existing.Equipped = false;
            }
        }

        new AbilityRecalculationService().Recalculate(character);
        return existing;
    }
}
