using Krynn.Core.Characters;
namespace ChampionsOfKrynn.Core.Characters;

public static class CharacterCombatAdjustments
{
    public static sbyte DexterityMissile(Character character) =>
        character is null
            ? throw new ArgumentNullException(nameof(character))
            : (sbyte)(character.Abilities[Ability.Dexterity].Current switch
            {
                <= 2 => -4,
                >= 3 and <= 5 =>
                    (sbyte)(character.Abilities[Ability.Dexterity].Current - 6),
                >= 16 and <= 18 =>
                    (sbyte)(character.Abilities[Ability.Dexterity].Current - 15),
                >= 19 and <= 20 => 3,
                >= 21 and <= 23 => 4,
                >= 24 => 5,
                _ => 0,
            });

    public static sbyte DexterityArmor(Character character) =>
        character is null
            ? throw new ArgumentNullException(nameof(character))
            : (sbyte)(character.Abilities[Ability.Dexterity].Current switch
            {
                >= 1 and <= 3 => -4,
                >= 4 and <= 6 =>
                    (sbyte)(character.Abilities[Ability.Dexterity].Current - 7),
                >= 15 and <= 18 =>
                    (sbyte)(character.Abilities[Ability.Dexterity].Current - 14),
                >= 19 and <= 20 => 4,
                >= 21 and <= 23 => 5,
                >= 24 => 6,
                _ => 0,
            });

    public static byte TranslatedStrength(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);
        var strength =
            character.Abilities[Ability.Strength].Current;
        if (strength <= 17)
        {
            return strength;
        }

        if (strength is >= 19 and <= 25)
        {
            return checked((byte)(strength + 5));
        }

        if (strength != 18)
        {
            throw new ArgumentOutOfRangeException(
                nameof(character),
                strength,
                "Strength must be 0 through 25.");
        }

        return character.Progression.ExceptionalStrength switch
        {
            0 => 18,
            >= 1 and <= 50 => 19,
            >= 51 and <= 75 => 20,
            >= 76 and <= 90 => 21,
            >= 91 and <= 99 => 22,
            100 => 23,
            _ => throw new ArgumentOutOfRangeException(
                nameof(character),
                character.Progression.ExceptionalStrength,
                "Exceptional Strength must be 0 through 100."),
        };
    }

    public static sbyte StrengthToHit(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);
        if (!character.Progression.UsesStrength)
        {
            return 0;
        }

        return TranslatedStrength(character) switch
        {
            >= 1 and <= 3 => -3,
            >= 4 and <= 5 => -2,
            >= 6 and <= 7 => -1,
            >= 17 and <= 19 => 1,
            >= 20 and <= 22 => 2,
            >= 23 and <= 25 => 3,
            >= 26 and <= 27 => 4,
            >= 28 and <= 30 and var strength =>
                (sbyte)(strength - 23),
            _ => 0,
        };
    }

    public static sbyte StrengthDamage(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);
        if (!character.Progression.UsesStrength)
        {
            return 0;
        }

        return TranslatedStrength(character) switch
        {
            >= 1 and <= 2 => -2,
            >= 3 and <= 5 => -1,
            16 => 1,
            >= 17 and <= 19 and var strength =>
                (sbyte)(strength - 16),
            >= 20 and <= 29 and var strength =>
                (sbyte)(strength - 17),
            30 => 14,
            _ => 0,
        };
    }
}
