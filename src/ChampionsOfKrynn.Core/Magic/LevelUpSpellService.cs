using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Magic;

public sealed class LevelUpSpellService
{
    private static readonly byte[,][] KnownSpells =
    {
        {
            [10, 11, 14, 15, 16, 18, 19, 21],
            [29, 34, 33],
            [46, 47, 49, 51, 52, 54],
            [85, 87, 81, 82, 86, 88, 89],
        },
        {
            [9, 11, 12, 15, 18, 19, 20],
            [29, 30, 31, 32, 34, 35],
            [45, 47, 48, 50, 51, 55],
            [85, 87, 83, 84],
        },
    };

    public IReadOnlyList<SpellId> GetAvailableSpells(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);
        var robeIndex = character.Identity.RobeOrder == 1 ? 0 : 1;
        var available = new List<SpellId>();

        for (var spellLevel = 1; spellLevel <= 4; spellLevel++)
        {
            if (character.SpellSlots.Get(3, (byte)spellLevel) == 0)
            {
                continue;
            }

            foreach (var spellId in KnownSpells[robeIndex, spellLevel - 1])
            {
                var spell = SpellId.FromChampions(spellId);
                if (!character.Spells.Known[spellId - 1])
                {
                    available.Add(spell);
                }
            }
        }

        return available;
    }

    public void Learn(Character character, SpellId spell)
    {
        ArgumentNullException.ThrowIfNull(character);
        if (!GetAvailableSpells(character).Contains(spell))
        {
            throw new ArgumentOutOfRangeException(
                nameof(spell),
                "The spell is not available at this level.");
        }

        character.Spells.SetKnown(spell, true);
    }
}
