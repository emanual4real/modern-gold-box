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
        character.Spells.SpellPreparationElapsedMinutes = 0;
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

    public static IReadOnlyList<CampSpellCompletion> CompleteParty(IEnumerable<Character> party)
    {
        ArgumentNullException.ThrowIfNull(party);
        var completed = new List<CampSpellCompletion>();
        foreach (var character in party)
        {
            while (CompleteNext(character, completed))
            {
            }
            character.Spells.SpellPreparation = 0;
            character.Spells.SpellPreparationElapsedMinutes = 0;
        }

        return completed;
    }

    public static CampSpellCompletion? CompleteNext(
        Character character)
    {
        ArgumentNullException.ThrowIfNull(character);
        var completed = new List<CampSpellCompletion>(1);
        CompleteNext(character, completed);
        return completed.Count == 0
            ? null
            : completed[0];
    }

    private static bool CompleteNext(
        Character character,
        ICollection<CampSpellCompletion> completed)
    {
        foreach (var item in character.Inventory.ToArray())
        {
            if (item.Variant is not ScrollData scroll)
            {
                continue;
            }
            var spells = new[]
            {
                scroll.First,
                scroll.Second,
                scroll.Third,
            };
            for (var index = 0; index < spells.Length; index++)
            {
                if (!spells[index].Pending ||
                    spells[index].Spell.Value is < 1 or > 107)
                {
                    continue;
                }
                var spell = spells[index].Spell;
                spells[index] = new(new(0), false);
                item.ReplaceVariant(new ScrollData(
                    spells[0],
                    spells[1],
                    spells[2]));
                character.Spells.SetKnown(spell, true);
                completed.Add(new(
                    character.Identity.Id,
                    spell,
                    true));
                if (spells.All(entry => entry.Spell.Value == 0))
                {
                    character.RemoveItem(item.Id);
                }
                return true;
            }
        }

        for (var slot = 0;
             slot < character.Spells.Memorized.Count;
             slot++)
        {
            var memorized =
                character.Spells.Memorized[slot];
            if (memorized is not { Pending: true })
            {
                continue;
            }
            character.Spells.SetMemorized(
                slot,
                memorized.Spell);
            completed.Add(new(
                character.Identity.Id,
                memorized.Spell,
                false));
            return true;
        }
        return false;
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
            if (first.Spell.Value == 0 && second.Spell.Value == 0 && third.Spell.Value == 0)
            {
                character.RemoveItem(item.Id);
            }
        }

        ScrollSpell CompleteScrollSpell(ScrollSpell scrollSpell)
        {
            if (!scrollSpell.Pending || scrollSpell.Spell.Value is < 1 or > 107)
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
