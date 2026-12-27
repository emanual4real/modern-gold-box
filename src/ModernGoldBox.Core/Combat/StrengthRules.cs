namespace ModernGoldBox.Core.Combat;

/// <summary>
/// charhlp.pas TranslatedStrength (CoK 834-849, DKK 872-886), StrToHitAdjust (CoK 851-868, DKK 888-904) and StrDamageAdjust
/// (CoK 870-885, DKK 906-920): the same tables in both games. Whether a character gets the bonuses at all is the caller's check.
/// Also fxengine.pas StrengthModifier (CoK 723-728, DKK 768-773), StrengthEffectToStrength (CoK 735-744, DKK 780-789) and the
/// test of AdjustForNewStrength (CoK 746-763, DKK 791-803).
/// </summary>
public static class StrengthRules
{
    /// <summary>
    /// Strength on one scale: 0..17 as is; 18 by exceptional Strength (none 18, 1-50 19, 51-75 20, 76-90 21, 91-99 22, 100 23);
    /// 19..25 as 24..30.
    /// </summary>
    // SOURCE DEFECT: both games leave the result undefined for a Strength above 25 and for an 18 with an exceptional Strength above
    // 100, since the case has no else. C# has no such value, so those are 0, which gives no bonus (DKK's handling, for both games;
    // user, 2026-12-26).
    public static byte Translated(byte strength, byte exceptionalStrength) => strength switch
    {
        <= 17 => strength,
        18 => exceptionalStrength switch
        {
            0 => 18,
            <= 50 => 19,
            <= 75 => 20,
            <= 90 => 21,
            <= 99 => 22,
            100 => 23,
            _ => 0,
        },
        <= 25 => (byte)(strength + 5),
        _ => 0,
    };

    /// <summary>
    /// How an effect stores a Strength: 18 with exceptional Strength as the exceptional value + 1 (1 to 101), any other base
    /// Strength as the base + 100. A Byte sum, so it wraps.
    /// </summary>
    public static byte ToEffectStrength(byte strength, byte exceptional) =>
        strength == 18 ? unchecked((byte)(exceptional + 1)) : unchecked((byte)(strength + 100));

    /// <summary>
    /// The Strength an effect stores: bit 7 is ignored; up to 101 is Strength 18 with exceptional Strength of the value less 1,
    /// above that Strength of the value less 100 with no exceptional Strength.
    /// </summary>
    public static (byte Strength, byte Exceptional) FromEffectStrength(byte effectStrength)
    {
        var value = (byte)(effectStrength & 0x7F);
        return value <= 101 ? ((byte)18, unchecked((byte)(value - 1))) : (unchecked((byte)(value - 100)), (byte)0);
    }

    /// <summary>True when a new Strength beats the character's own: a higher base, or 18 with higher exceptional Strength.</summary>
    public static bool Improves(byte strength, byte exceptional, byte baseStrength, byte baseExceptional) =>
        strength > baseStrength || (strength == 18 && exceptional > baseExceptional);

    /// <summary>What a translated Strength adds to THAC0.</summary>
    public static sbyte ToHitAdjustment(byte translated) => translated switch
    {
        >= 1 and <= 3 => -3,
        4 or 5 => -2,
        6 or 7 => -1,
        >= 17 and <= 19 => 1,
        >= 20 and <= 22 => 2,
        >= 23 and <= 25 => 3,
        26 or 27 => 4,
        >= 28 and <= 30 => (sbyte)(translated - 23),
        _ => 0,
    };

    /// <summary>What a translated Strength adds to damage.</summary>
    public static sbyte DamageAdjustment(byte translated) => translated switch
    {
        1 or 2 => -2,
        >= 3 and <= 5 => -1,
        16 => 1,
        >= 17 and <= 19 => (sbyte)(translated - 16),
        >= 20 and <= 29 => (sbyte)(translated - 17),
        30 => 14,
        _ => 0,
    };
}
