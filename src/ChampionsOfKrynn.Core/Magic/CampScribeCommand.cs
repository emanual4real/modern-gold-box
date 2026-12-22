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
            return CampScribeResult.Failure($"Unknown spell ID {spellId.ChampionsNumber}.");
        }

        if (spellId.ChampionsNumber > 0 && character.Spells.Known[spellId.ChampionsNumber - 1])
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

        // camp.pas:575-586 marks the first item of any kind whose three overlaid spell-slot bytes hold this ID
        // (types.pas:30-39: charges/effect/special share storage with spells[1..3]); every variant is searched.
        // SOURCE DEFECT: camp.pas:575-586 does not check the item type, so a non-scroll whose charges, effect or
        // special byte equals the spell ID gets its $80 bit set. Preserved as in the source.
        foreach (var item in character.Inventory)
        {
            if (TryMarkAnyVariant(item.Variant, spellId, out var updated))
            {
                item.ReplaceVariant(updated);
                return CampScribeResult.Success();
            }
        }

        return CampScribeResult.Failure("The selected scroll spell was not found.");
    }

    private static bool TryMarkAnyVariant(
        ItemVariant variant,
        SpellId spellId,
        out ItemVariant updated)
    {
        const byte PendingFlag = 0x80;
        updated = variant;
        switch (variant)
        {
            case ScrollData scroll when TryMarkPending(scroll, spellId, null, out var marked):
                updated = marked;
                return true;
            case StandardItemData standard:
                if (standard.Charges == spellId.ChampionsNumber)
                {
                    updated = standard with { Charges = (byte)(standard.Charges | PendingFlag) };
                }
                else if (standard.Effect == spellId.ChampionsNumber)
                {
                    updated = standard with { Effect = (byte)(standard.Effect | PendingFlag) };
                }
                else if (standard.Special == spellId.ChampionsNumber)
                {
                    updated = standard with { Special = (byte)(standard.Special | PendingFlag) };
                }

                return !ReferenceEquals(updated, variant);
            case RandomItemData random:
                if (random.First.Spell == spellId)
                {
                    updated = random with { First = random.First with { Pending = true } };
                }
                else if (random.Second.Spell == spellId)
                {
                    updated = random with { Second = random.Second with { Pending = true } };
                }
                else if (random.Third.Spell == spellId)
                {
                    updated = random with { Third = random.Third with { Pending = true } };
                }

                return !ReferenceEquals(updated, variant);
            default:
                return false;
        }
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
