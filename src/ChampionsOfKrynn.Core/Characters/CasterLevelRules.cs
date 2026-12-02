using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Characters;

public static class CasterLevelRules
{
    public static int Calculate(
        Character character,
        SpellDefinition spell,
        sbyte mageRobeAdjustment = 0,
        bool usedItem = false)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(spell);
        var result = CalculateCore(
            character,
            spell.CastClass,
            mageRobeAdjustment);
        return usedItem && spell.CastClass != 4 ? 6 : result;
    }

    private static int CalculateCore(
        Character character,
        byte castClass,
        sbyte mageRobeAdjustment)
    {
        var cleric = character.Progression.EffectiveLevel(0);
        var mage = character.Progression.EffectiveLevel(5);
        var knight = character.Progression.EffectiveLevel(7);
        var ranger = character.Progression.EffectiveLevel(4);
        if (cleric == 0 && mage == 0 &&
            knight < 9 && ranger < 8)
        {
            return 6;
        }

        return castClass switch
        {
            0 or 2 => Math.Max(cleric, knight - 8),
            1 => Math.Max(0, ranger - 7),
            3 => Math.Max(
                mage +
                    (character.Progression.ClassLevels[5] > 0 &&
                        character.Identity.RobeOrder > 0
                            ? mageRobeAdjustment
                            : 0),
                ranger - 8),
            4 => 12,
            _ => throw new ArgumentOutOfRangeException(
                nameof(castClass)),
        };
    }
}
