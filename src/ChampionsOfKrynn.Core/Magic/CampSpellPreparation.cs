using Krynn.Core.Magic;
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
        return SpellStorageRules.PreparationMinutes(character, spell => SpellLevel(SpellId.FromChampions(checked((byte)spell))));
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
