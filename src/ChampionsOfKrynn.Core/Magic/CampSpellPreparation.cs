using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;

namespace ChampionsOfKrynn.Core.Magic;

public sealed class CampSpellPreparation
{
    private readonly IReadOnlyDictionary<SpellId, SpellDefinition> spells;

    public CampSpellPreparation(IEnumerable<SpellDefinition> spells)
    {
        ArgumentNullException.ThrowIfNull(spells);
        this.spells = spells.ToDictionary(spell => spell.Id);
    }

    public int CalculateMinutes(Character character)
    {
        var total = CalculateTotalMinutes(character);
        return Math.Max(
            0,
            total - character.Spells.SpellPreparationElapsedMinutes);
    }

    public int CalculateTotalMinutes(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);
        byte memorizedLevels = 0;
        byte scribedLevels = 0;
        var maximumMemorizedLevel = 0;
        var maximumScribedLevel = 0;

        foreach (var slot in character.Spells.Memorized)
        {
            if (slot is not { Pending: true })
            {
                continue;
            }

            var level = SpellLevel(slot.Spell);
            if (level == 0)
            {
                level = 1;
            }

            maximumMemorizedLevel = Math.Max(maximumMemorizedLevel, level);
            // SOURCE DEFECT: the level totals are bytes and wrap at 256.
            memorizedLevels = unchecked(
                (byte)(memorizedLevels + level));
        }

        foreach (var item in character.Inventory)
        {
            if (!ScrollCastingRules.IsReadable(item) ||
                item.Variant is not ScrollData scroll)
            {
                continue;
            }

            AddScribed(scroll.First);
            AddScribed(scroll.Second);
            AddScribed(scroll.Third);
        }

        var baseHours = memorizedLevels > 0 || scribedLevels > 0 ? 4 : 0;
        if (maximumMemorizedLevel > 2 || maximumScribedLevel > 2)
        {
            baseHours = 6;
        }

        character.Spells.SpellPreparation = checked((short)baseHours);
        return baseHours * 60 + memorizedLevels * 15 + scribedLevels * 15;

        void AddScribed(ScrollSpell spell)
        {
            if (!spell.Pending)
            {
                return;
            }

            var level = SpellLevel(spell.Spell);
            maximumScribedLevel = Math.Max(maximumScribedLevel, level);
            scribedLevels = unchecked(
                (byte)(scribedLevels + level));
        }
    }

    public byte SpellLevel(SpellId id)
    {
        if (!spells.TryGetValue(id, out var spell))
        {
            throw new InvalidOperationException($"No spell definition exists for spell ID {id.Value}.");
        }

        return spell.Level;
    }

    public IReadOnlyList<CampSpellCompletion> Advance(Character character, int elapsedMinutes)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentOutOfRangeException.ThrowIfNegative(elapsedMinutes);
        var remaining = CalculateMinutes(character);
        character.Spells.SpellPreparationElapsedMinutes += Math.Min(elapsedMinutes, remaining);
        if (elapsedMinutes < remaining)
        {
            return [];
        }

        return CampSpellActivities.CompleteParty([character]);
    }
}
