namespace ModernGoldBox.Core.Combat;

/// <summary>
/// charhlp.pas TranslatedStrength (CoK 834-849, DKK 872-886), StrToHitAdjust (CoK 851-868, DKK 888-904) and StrDamageAdjust
/// (CoK 870-885, DKK 906-920): the same tables in both games. Whether a character gets the bonuses at all is the caller's check.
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
