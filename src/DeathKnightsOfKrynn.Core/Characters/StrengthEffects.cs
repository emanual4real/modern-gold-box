namespace DeathKnightsOfKrynn.Core.Characters;

/// <summary>fxengine.pas (DKK): how a Strength is stored in an effect's strength byte (768-773, 780-789, 791-803).</summary>
public static class StrengthEffects
{
    /// <summary>
    /// fxengine.pas:StrengthModifier: Strength 18 with exceptional Strength becomes the exceptional value + 1 (1 to 101); any other
    /// base Strength becomes the base + 100. A Byte sum, so it wraps.
    /// </summary>
    public static byte StrengthModifier(byte baseStrength, byte exceptional) =>
        baseStrength == 18 ? unchecked((byte)(exceptional + 1)) : unchecked((byte)(baseStrength + 100));

    /// <summary>
    /// fxengine.pas:StrengthEffectToStrength: bit 7 of the effect's strength is ignored; up to 101 is Strength 18 with exceptional
    /// Strength of the value less 1, above that Strength of the value less 100 with no exceptional Strength.
    /// </summary>
    public static (byte BaseStrength, byte Exceptional) ToStrength(byte effectStrength)
    {
        var value = (byte)(effectStrength & 0x7F);
        return value <= 101 ? ((byte)18, unchecked((byte)(value - 1))) : (unchecked((byte)(value - 100)), (byte)0);
    }

    /// <summary>
    /// fxengine.pas:AdjustForNewStrength: when the new Strength beats the character's own (a higher base, or 18 with higher
    /// exceptional Strength), the effect strength to store for it; otherwise null (the spell does nothing).
    /// </summary>
    public static byte? AdjustForNewStrength(DeathKnightsCharacter character, byte baseStrength, byte exceptional) =>
        baseStrength > character.Abilities[0].Base
            || (baseStrength == 18 && exceptional > character.BaseExceptionalStrength)
            ? StrengthModifier(baseStrength, exceptional)
            : null;
}
