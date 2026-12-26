using Krynn.Core.Characters;

namespace Krynn.Core.Spells;

/// <summary>magic.pas:ClassCanCastSpell (DKK 532-552), used by both games.</summary>
public static class KrynnCastingRules
{
    /// <summary>Whether a character's classes and abilities let it cast a spell of a cast class.</summary>
    /// <param name="castClass">The spell table's cast class: 0 cleric, 1 druid, 2 deity gift, 3 mage.</param>
    /// <param name="wearsBodyArmor">Body armor keeps a Human from casting mage spells in a fight, unless a Ranger above level 8.</param>
    // DECIDED (user, 2026-12-24, MG-4): DKK's rule in both games. CoK (magic.pas:466-487) gives Paladins no cleric spells, lets a
    // Ranger cast druid spells above level 6 (not 7), and asks no Mage level for mage spells.
    // DECIDED (user, 2026-12-23): the source also counts CoK's earlier class levels; dual classing is removed.
    public static bool ClassCanCast(
        int castClass,
        IReadOnlyList<sbyte> classLevels,
        byte wisdom,
        byte intelligence,
        Race race,
        bool wearsBodyArmor,
        bool inCombat)
    {
        ArgumentNullException.ThrowIfNull(classLevels);
        int Level(CharacterClass of) => classLevels[(int)of];
        return castClass switch
        {
            0 or 2 => wisdom > 8 &&
                (Level(CharacterClass.Cleric) > 0 || Level(CharacterClass.Knight) > 5 || Level(CharacterClass.Paladin) > 8),
            1 => wisdom > 8 && Level(CharacterClass.Ranger) > 7,
            3 => intelligence > 8 &&
                !(race == Race.Human && wearsBodyArmor && Level(CharacterClass.Ranger) <= 8 && inCombat) &&
                (Level(CharacterClass.Ranger) > 8 || Level(CharacterClass.Mage) > 0),
            _ => false,
        };
    }
}
