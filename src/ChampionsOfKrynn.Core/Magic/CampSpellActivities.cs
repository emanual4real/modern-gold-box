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
            // PORT DEFECT: user override (CoK). Spells waiting to be
            // memorized are kept, as in DKK (camp.pas:192-200);
            // camp.pas:201-211 also clears them.
            character.Spells.SpellPreparation = 0;
            ResetScribe(character);
        }
    }

    public static IReadOnlyList<CampSpellCompletion> CompleteParty(IEnumerable<Character> party)
    {
        ArgumentNullException.ThrowIfNull(party);
        var completed = new List<CampSpellCompletion>();
        foreach (var character in party)
        {
            CompleteScribe(character, completed);
            CompleteMemorize(character, completed);
            character.Spells.SpellPreparation = 0;
        }

        return completed;
    }

    private static void CompleteScribe(
        Character character,
        ICollection<CampSpellCompletion> completed)
    {
        foreach (var item in character.Inventory.ToArray())
        {
            if (item.Variant is not ScrollData scroll)
            {
                continue;
            }

            var first = CompleteScrollSpell(scroll.First);
            var second = CompleteScrollSpell(scroll.Second);
            var third = CompleteScrollSpell(scroll.Third);
            item.ReplaceVariant(new ScrollData(first, second, third));
            if (first.Spell.ChampionsNumber == 0 && second.Spell.ChampionsNumber == 0 && third.Spell.ChampionsNumber == 0)
            {
                character.RemoveItem(item.Id);
            }
        }

        ScrollSpell CompleteScrollSpell(ScrollSpell scrollSpell)
        {
            if (!scrollSpell.Pending || scrollSpell.Spell.ChampionsNumber is < 1 or > 107)
            {
                return scrollSpell;
            }

            character.Spells.SetKnown(scrollSpell.Spell, true);
            completed.Add(new(character.Identity.Id, scrollSpell.Spell, true));
            return new(new(0), false);
        }
    }

    private static void CompleteMemorize(
        Character character,
        ICollection<CampSpellCompletion> completed)
    {
        for (var slot = 0; slot < character.Spells.Memorized.Count; slot++)
        {
            var memorized = character.Spells.Memorized[slot];
            if (memorized is not { Pending: true })
            {
                continue;
            }

            character.Spells.SetMemorized(slot, memorized.Spell);
            completed.Add(new(character.Identity.Id, memorized.Spell, false));
        }
    }
}
