using ModernGoldBox.Core.Items;
using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;

namespace DeathKnightsOfKrynn.Core.Combat;

/// <summary>GDVars.treasureItems and GDVars.prevTreasure: what the fight has dropped for the party to take.</summary>
public sealed class TreasurePile
{
    private readonly List<Item> items = [];

    public IReadOnlyList<Item> Items => items;

    /// <summary>GDVars.prevTreasure: the item dropped last, which the next one goes after.</summary>
    public Item? Previous { get; private set; }

    /// <summary>
    /// cbtacts.pas:MakeAttack, lines 931-941: a dropped item goes at the end of the pile, or after the one dropped last
    /// when that is found first.
    /// </summary>
    public void Drop(Item item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (items.Count == 0)
        {
            items.Add(item);
        }
        else
        {
            var index = 0;
            while (index < items.Count - 1 && !ReferenceEquals(items[index], Previous))
            {
                index++;
            }

            items.Insert(index + 1, item);
        }

        Previous = item;
    }

    /// <summary>
    /// postcbt.pas:DetermineLootExp (59-80): a monster's item goes at the head of the pile, a copy that is not equipped.
    /// </summary>
    public void AddAtHead(Item item)
    {
        ArgumentNullException.ThrowIfNull(item);
        items.Insert(0, item.With(_w => { _w.Equipped = false; }));
    }

    /// <summary>
    /// postcbt.pas:LootTakeItemMenu (345-350): takes a chosen item out of the pile once a character has a copy of it. False when it is
    /// not in the pile.
    /// </summary>
    public bool Take(Item item)
    {
        var index = items.FindIndex(candidate => ReferenceEquals(candidate, item));
        if (index < 0)
        {
            return false;
        }

        items.RemoveAt(index);
        if (ReferenceEquals(Previous, item))
        {
            Previous = null;
        }

        return true;
    }

    /// <summary>postcbt.pas:PostCombatSummary (252-257): the treasure of a party that fled is thrown away.</summary>
    public void Clear()
    {
        items.Clear();
        Previous = null;
    }
}
