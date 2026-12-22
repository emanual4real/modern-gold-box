using ModernGoldBox.Engine;

namespace DeathKnightsOfKrynn.Core.Combat;

/// <summary>
/// The order in which creatures act in a round (combat.pas:OrderCreatures, lines 191-231):
/// highest initiative first, a tie settled by a coin flip as each creature is inserted.
/// </summary>
public static class CombatOrder
{
    /// <summary>GDVars.combatOrder holds 72 slots, 1..72.</summary>
    public const int Slots = 72;

    // The insertion search stops at slot 65 (combat.pas:204, "i < 65").
    private const int SearchLimit = 65;

    /// <summary>
    /// Orders <paramref name="creatures"/>, given in party-list order, for one round.
    /// </summary>
    /// <param name="initiative">The creature's initiative, a ShortInt (-128..127).</param>
    /// <returns>The creatures in turn order; the source's array ends where the first empty slot is.</returns>
    // The slots are kept as in the source (an array of 72, shifted down on insertion) so that
    // the ties, the empty-slot value of -1 and a creature past the 72nd slot behave the same.
    public static IReadOnlyList<T> Order<T>(IReadOnlyList<T> creatures, Func<T, sbyte> initiative, IRandom random)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(creatures);
        ArgumentNullException.ThrowIfNull(initiative);
        ArgumentNullException.ThrowIfNull(random);
        var dice = new DiceRoller(random);
        var slots = new T?[Slots + 1];
        foreach (var creature in creatures)
        {
            var current = initiative(creature);
            var i = 1;
            var more = true;
            while (i < SearchLimit && more)
            {
                var slot = slots[i] is { } occupant ? initiative(occupant) : (sbyte)-1;
                if (current > slot || (current == slot && dice.Roll(1, 2) == 1))
                {
                    more = false;
                }
                else
                {
                    i++;
                }
            }

            var saved = slots[i];
            slots[i] = creature;
            if (saved is null)
            {
                continue;
            }

            var j = i;
            more = true;
            while (j < Slots && more)
            {
                j++;
                var next = slots[j];
                slots[j] = saved;
                saved = next;
                if (next is null)
                {
                    more = false;
                }
            }
        }

        // CombatMain walks the slots until the first empty one (combat.pas:111-115).
        var ordered = new List<T>();
        for (var i = 1; i <= Slots && slots[i] is { } creature; i++)
        {
            ordered.Add(creature);
        }

        return ordered;
    }
}
