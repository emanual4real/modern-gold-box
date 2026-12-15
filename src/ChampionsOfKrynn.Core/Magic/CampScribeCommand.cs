using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;

namespace ChampionsOfKrynn.Core.Magic;

public sealed class CampScribeCommand
{
    private readonly IReadOnlyDictionary<SpellId, SpellDefinition> definitions;

    public CampScribeCommand(IEnumerable<SpellDefinition> definitions)
    {
        ArgumentNullException.ThrowIfNull(definitions);
        this.definitions = definitions.ToDictionary(definition => definition.Id);
    }

    public CampScribeResult Execute(Character character, SpellId spellId)
        => Execute(character, spellId, null);

    public CampScribeResult Execute(
        Character character,
        SpellId spellId,
        Item? sourceScroll,
        byte? sourceSlot = null)
    {
        ArgumentNullException.ThrowIfNull(character);
        if (!definitions.TryGetValue(spellId, out var definition))
        {
            return CampScribeResult.Failure($"Unknown spell ID {spellId.Value}.");
        }

        if (spellId.Value > 0 && character.Spells.Known[spellId.Value - 1])
        {
            return CampScribeResult.Failure("You already know that spell.");
        }

        foreach (var item in character.Inventory)
        {
            if (item.Variant is not ScrollData scroll)
            {
                continue;
            }

            if (HasPending(scroll, spellId))
            {
                return CampScribeResult.Failure("You are already scribing that spell.");
            }
        }

        if (definition.CastClass == 2 ||
            definition.Level is < 1 or > 5 ||
            definition.CastClass >= 4 ||
            character.SpellSlots.Get(definition.CastClass, definition.Level) == 0)
        {
            return CampScribeResult.Failure("You can not scribe that spell.");
        }

        if (sourceScroll is not null)
        {
            if (!character.Inventory.Contains(sourceScroll) ||
                sourceScroll.Variant is not ScrollData sourceData ||
                !TryMarkPending(
                    sourceData,
                    spellId,
                    sourceSlot,
                    out var updated))
            {
                return CampScribeResult.Failure(
                    "The selected scroll spell was not found.");
            }

            sourceScroll.ReplaceVariant(updated);
            return CampScribeResult.Success();
        }

        // PORT DEFECT: origin source/champions-of-krynn/src/camp.pas:575-586 marks the first item of any kind
        // whose spell slot holds this ID; this searches scroll data only.
        foreach (var item in character.Inventory)
        {
            if (item.Variant is ScrollData scroll &&
                TryMarkPending(scroll, spellId, null, out var updated))
            {
                item.ReplaceVariant(updated);
                return CampScribeResult.Success();
            }
        }

        return CampScribeResult.Failure("The selected scroll spell was not found.");
    }

    private static bool HasPending(ScrollData scroll, SpellId spellId) =>
        scroll.First.Pending && scroll.First.Spell == spellId ||
        scroll.Second.Pending && scroll.Second.Spell == spellId ||
        scroll.Third.Pending && scroll.Third.Spell == spellId;

    private static bool TryMarkPending(
        ScrollData scroll,
        SpellId spellId,
        byte? selectedSlot,
        out ScrollData updated)
    {
        if (selectedSlot is > 2)
        {
            updated = scroll;
            return false;
        }

        if ((selectedSlot is null or 0) &&
            !scroll.First.Pending &&
            scroll.First.Spell == spellId)
        {
            updated = scroll with
            {
                First = scroll.First with { Pending = true },
            };
            return true;
        }

        if ((selectedSlot is null or 1) &&
            !scroll.Second.Pending &&
            scroll.Second.Spell == spellId)
        {
            updated = scroll with
            {
                Second = scroll.Second with { Pending = true },
            };
            return true;
        }

        if ((selectedSlot is null or 2) &&
            !scroll.Third.Pending &&
            scroll.Third.Spell == spellId)
        {
            updated = scroll with
            {
                Third = scroll.Third with { Pending = true },
            };
            return true;
        }

        updated = scroll;
        return false;
    }
}
