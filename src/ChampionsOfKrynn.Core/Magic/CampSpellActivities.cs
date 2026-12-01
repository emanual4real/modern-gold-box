using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;

namespace ChampionsOfKrynn.Core.Magic;

public static class CampSpellActivities
{
    public static void ResetMemorize(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);
        for (var slot = 0; slot < character.Spells.Memorized.Count; slot++)
        {
            if (character.Spells.Memorized[slot] is { Pending: true })
            {
                character.Spells.SetMemorized(slot, null);
            }
        }

        character.Spells.SpellPreparation = 0;
    }

    public static void ResetScribe(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);
        foreach (var item in character.Inventory)
        {
            if (item.Variant is ScrollData scroll)
            {
                item.ReplaceVariant(new ScrollData(
                    scroll.First with { Pending = false },
                    scroll.Second with { Pending = false },
                    scroll.Third with { Pending = false }));
            }
        }
    }

    public static void ResetParty(IEnumerable<Character> party)
    {
        ArgumentNullException.ThrowIfNull(party);
        foreach (var character in party)
        {
            ResetMemorize(character);
            ResetScribe(character);
        }
    }
}
