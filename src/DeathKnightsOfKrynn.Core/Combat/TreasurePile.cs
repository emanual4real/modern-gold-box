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
}
