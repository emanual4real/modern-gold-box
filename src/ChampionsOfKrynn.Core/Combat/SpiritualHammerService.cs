using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Combat;

public static class SpiritualHammerService
{
    /// <summary>
    /// effhndlr.pas:943-949 EffSpiritualHammer: the hammer is the first
    /// item of type 6 with third name ID 121.
    /// </summary>
    public static Item? FindItem(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);
        return character.Inventory.FirstOrDefault(item =>
            item.Type == KnownItemTypes.SpiritualHammer &&
            item.ThirdNameId == 121);
    }

    /// <summary>
    /// effhndlr.pas:954-980 EffSpiritualHammer with removed False: adds the
    /// hammer when the creature has none and fewer than 16 items.
    /// </summary>
    /// <param name="recalculate">
    /// CharHlp.RecalcStats, which ends the handler (line 982).
    /// </param>
    /// <returns>
    /// True when a hammer was created, which is when the source prints
    /// 'Gains an item' (line 980).
    /// </returns>
    public static bool Grant(
        Character character,
        Action<Character>? recalculate)
    {
        var hadHammer = FindItem(character) is not null;
        EnsureItem(character, recalculate);
        return !hadHammer && FindItem(character) is not null;
    }

    public static Item? EnsureItem(
        Character character,
        Action<Character>? recalculate)
    {
        ArgumentNullException.ThrowIfNull(character);
        var existing = FindItem(character);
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
                        KnownEffectIds.SpiritualHammer.ChampionsNumber,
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

        // effhndlr.pas:982: RecalcStats, whether or not a hammer was added.
        // PORT DEFECT: skipped when the caller has no item catalog.
        recalculate?.Invoke(character);
        return existing;
    }

    /// <summary>
    /// effhndlr.pas:951-952 EffSpiritualHammer with removed True: the first
    /// hammer goes. Its RecalcStats (line 982) is the caller's outer layer
    /// (CombatEffectLifecycleService, CampSession), which holds the item
    /// catalog.
    /// </summary>
    public static void RemoveItem(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);
        if (FindItem(character) is { } hammer)
        {
            character.RemoveItem(hammer.Id);
        }
    }
}
