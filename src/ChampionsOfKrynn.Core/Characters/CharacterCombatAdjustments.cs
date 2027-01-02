using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ModernGoldBox.Core.Combat;

namespace ChampionsOfKrynn.Core.Characters;

public static class CharacterCombatAdjustments
{
    public static sbyte DexterityMissile(Character character) =>
        character is null
            ? throw new ArgumentNullException(nameof(character))
            : DexterityRules.MissileAdjustment(character.Abilities[Ability.Dexterity].Current);

    public static sbyte DexterityArmor(Character character) =>
        character is null
            ? throw new ArgumentNullException(nameof(character))
            : DexterityRules.ArmorAdjustment(character.Abilities[Ability.Dexterity].Current);

    public static byte TranslatedStrength(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);
        return StrengthRules.Translated(character.Abilities[Ability.Strength].Current, character.Progression.ExceptionalStrength);
    }

    public static sbyte StrengthToHit(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);
        return character.Progression.UsesStrength ? StrengthRules.ToHitAdjustment(TranslatedStrength(character)) : (sbyte)0;
    }

    public static sbyte StrengthDamage(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);
        return character.Progression.UsesStrength ? StrengthRules.DamageAdjustment(TranslatedStrength(character)) : (sbyte)0;
    }
}
