using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Formats.Scripting;

public sealed class EclRobService
{
    private readonly IRandom random;
    private readonly EquipmentCommand? equipment;

    public EclRobService(
        IRandom random,
        EquipmentCommand? equipment = null)
    {
        this.random =
            random ?? throw new ArgumentNullException(nameof(random));
        this.equipment = equipment;
    }

    public IReadOnlyList<EclRobResult> Apply(
        Party party,
        IReadOnlyList<ushort> values)
    {
        ArgumentNullException.ThrowIfNull(party);
        ArgumentNullException.ThrowIfNull(values);
        if (values.Count != 3)
        {
            throw new ArgumentException(
                "ECL ROB requires three values.",
                nameof(values));
        }
        var whole = RequireByte(values[0]) != 0;
        var percentage = RequireByte(values[1]);
        var chance = RequireByte(values[2]);
        var targets = whole
            ? party.Members.ToArray()
            : party.Current is { } current
                ? [current]
                : [];
        var results =
            new List<EclRobResult>();
        foreach (var target in targets)
        {
            var before = target.Money;
            target.Money = ReduceMoney(
                before,
                percentage);
            var removed =
                RobItems(
                    target,
                    chance);
            results.Add(
                new(
                    target.Identity.Id,
                    before,
                    target.Money,
                    removed));
        }
        return results;
    }

    private IReadOnlyList<ItemId> RobItems(
        Character character,
        byte initialChance)
    {
        var removed =
            new List<ItemId>();
        var chance = initialChance;
        foreach (var item in
                 character.Inventory.ToArray())
        {
            if (item.Weight > 255)
            {
                chance = chance > 90
                    ? checked((byte)(chance - 90))
                    : (byte)0;
            }
            else if (item.Weight > 24)
            {
                chance = chance > 50
                    ? checked((byte)(chance - 50))
                    : (byte)0;
            }
            if (random.Next(1, 100) <= chance &&
                RemoveItem(character, item))
            {
                removed.Add(item.Id);
            }
        }
        RecalculateInventory(character, removed);
        return removed;
    }

    private bool RemoveItem(
        Character character,
        Item item)
    {
        if (item.Equipped && equipment is not null)
        {
            equipment.Toggle(character, item);
        }
        return character.RemoveItem(item.Id);
    }

    private static void RecalculateInventory(
        Character character,
        IReadOnlyCollection<ItemId> removedIds)
    {
        for (var slot = 0;
             slot < character.Runtime.Equipped.Count;
             slot++)
        {
            var equipped =
                character.Runtime.Equipped[slot];
            if (equipped is not null &&
                removedIds.Contains(equipped.Id))
            {
                character.Runtime.SetEquipped(
                    slot,
                    null);
            }
        }
        var itemWeight =
            character.Inventory.Sum(item =>
                item.Quantity > 0
                    ? checked(
                        (long)item.Weight *
                        item.Quantity)
                    : item.Weight);
        character.Runtime.ItemCount =
            checked((byte)character.Inventory.Count);
        character.Runtime.Encumbrance =
            checked((ushort)(
                itemWeight +
                character.Money.Copper +
                character.Money.Bronze +
                character.Money.Platinum +
                character.Money.Steel +
                character.Money.Gems +
                character.Money.Jewelry));
    }

    private static Money ReduceMoney(
        Money money,
        byte percentage)
    {
        var remaining =
            (100d - percentage) / 100d;
        return money with
        {
            Silver = (long)(
                money.Silver * remaining),
            Copper = (long)(
                money.Copper * remaining),
            Bronze = (long)(
                money.Bronze * remaining),
            Platinum = (long)(
                money.Platinum * remaining),
            Steel = (long)(
                money.Steel * remaining),
            Gems = (long)(
                money.Gems * remaining),
            Jewelry = (long)(
                money.Jewelry * remaining),
        };
    }

    private static byte RequireByte(
        ushort value) =>
        value <= byte.MaxValue
            ? (byte)value
            : throw new InvalidOperationException(
                $"ECL ROB value {value} is not a byte.");
}
