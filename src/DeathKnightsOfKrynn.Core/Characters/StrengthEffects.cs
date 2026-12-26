using ModernGoldBox.Core.Combat;

namespace DeathKnightsOfKrynn.Core.Characters;

/// <summary>fxengine.pas (DKK): how a Strength is stored in an effect's strength byte (768-773, 780-789, 791-803).</summary>
public static class StrengthEffects
{
    /// <summary>
    /// fxengine.pas:AdjustForNewStrength: when the new Strength beats the character's own (a higher base, or 18 with higher
    /// exceptional Strength), the effect strength to store for it; otherwise null (the spell does nothing).
    /// </summary>
    public static byte? AdjustForNewStrength(DeathKnightsCharacter character, byte baseStrength, byte exceptional) =>
        StrengthRules.Improves(baseStrength, exceptional, character.Abilities[0].Base, character.BaseExceptionalStrength)
            ? StrengthRules.ToEffectStrength(baseStrength, exceptional)
            : null;
}
