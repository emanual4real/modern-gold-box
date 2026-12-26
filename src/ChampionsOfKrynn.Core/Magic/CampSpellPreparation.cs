using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ModernGoldBox.Core.Magic;

namespace ChampionsOfKrynn.Core.Magic;

public sealed class CampSpellPreparation
{
    private readonly IReadOnlyDictionary<SpellId, SpellDefinition> spells;

    public CampSpellPreparation(IEnumerable<SpellDefinition> spells)
    {
        ArgumentNullException.ThrowIfNull(spells);
        this.spells = spells.ToDictionary(spell => spell.Id);
    }

    public int CalculateTotalMinutes(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);
        var time = new SpellPreparationTime();
        foreach (var slot in character.Spells.Memorized)
        {
            if (slot is { Pending: true })
            {
                time.AddMemorized(SpellLevel(slot.Spell));
            }
        }

        foreach (var item in character.Inventory)
        {
            if (!ScrollCastingRules.IsReadable(item) ||
                item.Variant is not ScrollData scroll)
            {
                continue;
            }

            foreach (var spell in (ScrollSpell[])[scroll.First, scroll.Second, scroll.Third])
            {
                if (spell.Pending)
                {
                    time.AddScribed(SpellLevel(spell.Spell));
                }
            }
        }

        character.Spells.SpellPreparation = time.BaseHours;
        return time.Minutes;
    }

    public byte SpellLevel(SpellId id)
    {
        if (!spells.TryGetValue(id, out var spell))
        {
            throw new InvalidOperationException($"No spell definition exists for spell ID {id.ChampionsNumber}.");
        }

        return spell.Level;
    }
}
