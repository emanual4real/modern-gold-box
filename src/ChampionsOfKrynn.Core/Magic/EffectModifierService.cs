using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Magic;

public sealed class EffectModifierService
{
    public int GetModifier(
        Character character,
        EffectModifierKind kind,
        int? saveType = null)
    {
        ArgumentNullException.ThrowIfNull(character);
        return character.Effects.Sum(effect =>
            GetModifier(effect.Id, kind, character, saveType));
    }

    private static int GetModifier(
        EffectId effect,
        EffectModifierKind kind,
        Character character,
        int? saveType) =>
        effect.Value switch
        {
            1 when kind == EffectModifierKind.AttackRoll => 1,
            2 when kind == EffectModifierKind.AttackRoll => -1,
            33 when kind == EffectModifierKind.AttackRoll => -4,
            33 when kind is EffectModifierKind.FrontArmorClass or
                EffectModifierKind.RearArmorClass => -4,
            33 when kind == EffectModifierKind.SavingThrow => -4,
            36 when kind == EffectModifierKind.AttackRoll => -4,
            36 when kind == EffectModifierKind.SavingThrow => -4,
            57 when kind == EffectModifierKind.AttackRoll => 2,
            57 when kind is EffectModifierKind.FrontArmorClass or
                EffectModifierKind.RearArmorClass => 2,
            94 when kind == EffectModifierKind.SavingThrow &&
                saveType is 0 or 2 or 4 =>
                ConstitutionSaveBonus(character),
            118 when kind == EffectModifierKind.AttackRoll => -2,
            119 when kind == EffectModifierKind.AttackRoll => -1,
            _ => 0,
        };

    private static int ConstitutionSaveBonus(Character character) =>
        character.Abilities[Ability.Constitution].Current switch
        {
            >= 4 and <= 6 => 1,
            >= 7 and <= 10 => 2,
            >= 11 and <= 13 => 3,
            >= 14 and <= 17 => 4,
            >= 18 => 5,
            _ => 0,
        };
}
