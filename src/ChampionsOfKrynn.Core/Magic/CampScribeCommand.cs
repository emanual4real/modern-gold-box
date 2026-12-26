using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using Krynn.Core.Magic;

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
            return CampScribeResult.Failure($"Unknown spell ID {spellId.ChampionsNumber}.");
        }

        var refusal = CampSpellRules.ScribeRefusal(
            spellId.ChampionsNumber > 0 && character.Spells.Known[spellId.ChampionsNumber - 1],
            () => character.Inventory.Any(item => item.Variant is ScrollData scroll && HasPending(scroll, spellId)),
            // The special list and the levels past the fifth have no slot row, so nothing of theirs is scribed.
            () => definition.CastClass is not 2 and < 4 && definition.Level is >= 1 and <= 5 &&
                character.SpellSlots.Get(definition.CastClass, definition.Level) > 0);
        if (refusal is { } why)
        {
            return CampScribeResult.Failure(why switch
            {
                ScribeResult.AlreadyKnown => CampSpellRules.AlreadyKnows,
                ScribeResult.AlreadyScribing => CampSpellRules.AlreadyScribing,
                _ => CampSpellRules.CannotScribe,
            });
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

        // DECIDED (user, 2026-12-23, Fix; CA-D9): camp.pas:575-586 marks the first item of any kind whose three overlaid spell-slot bytes hold this ID
        // (types.pas:30-39: charges/effect/special share storage with spells[1..3]), so a non-scroll whose charges, effect or special byte equalled the
        // spell ID got its $80 bit set and the real scroll stayed unmarked. Only readable scrolls are marked here, as the "already scribing" check
        // above already considers only them.
        foreach (var item in character.Inventory)
        {
            if (ScrollCastingRules.IsReadable(item) && item.Variant is ScrollData scroll && TryMarkPending(scroll, spellId, null, out var marked))
            {
                item.ReplaceVariant(marked);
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
