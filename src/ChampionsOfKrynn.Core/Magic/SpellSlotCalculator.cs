using Krynn.Core.Characters;
using Krynn.Core.Deities;
using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Magic;

public sealed class SpellSlotCalculator
{
    private readonly IReadOnlyDictionary<SpellId, SpellDefinition> spells;

    public SpellSlotCalculator(IEnumerable<SpellDefinition> spells)
    {
        ArgumentNullException.ThrowIfNull(spells);
        this.spells = spells.ToDictionary(spell => spell.Id);
    }

    public SpellSlotAvailability Calculate(
        Character character,
        byte spellLevel,
        byte spellClass,
        byte priorSpecialUsedSlots = 0)
    {
        ArgumentNullException.ThrowIfNull(character);
        if (spellClass == 2)
        {
            return CalculateSpecial(character, priorSpecialUsedSlots);
        }

        // SOURCE DEFECT: camp.pas:243-250 (SpellSlotsRemaining) indexes
        // slots[spellClass, spellLevel], and slots is array[0..3, 1..5]
        // (types.pas:336). Restoration (spell 56) is class 0 but level 7,
        // so the Pascal read runs into the next class's row, and class 4
        // spells never reach it (magic.pas:485). C# cannot read past the
        // array; the port rejects such a definition
        // (docs/krynn/cok/reference/camp-notes.md, 'range guard'). TryCalculate is
        // the non-throwing form for lists that filter by remaining slots.
        if (spellLevel is < 1 or > 5 || spellClass >= 4)
        {
            throw new ArgumentOutOfRangeException(nameof(spellLevel));
        }

        byte used = 0;
        foreach (var slot in character.Spells.Memorized)
        {
            if (slot is null)
            {
                continue;
            }

            var definition = GetSpell(slot.Spell);
            if (definition.Level == spellLevel && definition.CastClass == spellClass)
            {
                used = checked((byte)(used + 1));
            }
        }

        var allowance = character.SpellSlots.Get(spellClass, spellLevel);
        var remaining = used > allowance ? (byte)0 : (byte)(allowance - used);
        return new(remaining, used);
    }

    /// <summary>
    /// <see cref="Calculate"/>, or null for a spell whose class and level
    /// have no slot row (see the SOURCE DEFECT note in Calculate), which
    /// can never be memorized in camp.
    /// </summary>
    public SpellSlotAvailability? TryCalculate(
        Character character,
        byte spellLevel,
        byte spellClass,
        byte priorSpecialUsedSlots = 0) =>
        spellClass != 2 && (spellLevel is < 1 or > 5 || spellClass >= 4)
            ? null
            : Calculate(
                character,
                spellLevel,
                spellClass,
                priorSpecialUsedSlots);

    private SpellSlotAvailability CalculateSpecial(Character character, byte priorUsedSlots)
    {
        if (character.Progression.ClassLevels[(int)CharacterClass.Cleric] <= 0)
        {
            throw new InvalidOperationException("The special list requires positive cleric levels.");
        }

        var allowance = DeityRules.SpecialListAllowance(character.Identity.Deity);
        foreach (var slot in character.Spells.Memorized)
        {
            if (slot?.Spell.ChampionsNumber is >= 101 and <= 107)
            {
                allowance = Math.Max(0, allowance - 1);
            }
        }

        return new(checked((byte)allowance), priorUsedSlots);
    }

    private SpellDefinition GetSpell(SpellId id)
    {
        if (!spells.TryGetValue(id, out var spell))
        {
            throw new InvalidOperationException($"No spell definition exists for spell ID {id.ChampionsNumber}.");
        }

        return spell;
    }
}
