namespace ModernGoldBox.Core.Magic;

/// <summary>magic.pas:CalcSpellRange (CoK 794-805, DKK 871-882). The spell table and the caster level are the game's.</summary>
public static class SpellRangeRules
{
    /// <summary>The caster level of a spell cast from an item.</summary>
    public const byte ItemCasterLevel = 6;

    /// <summary>
    /// The range plus the range per level times the caster level, as a Byte sum that wraps. A spell with a target area gets at
    /// least 1, and 255 (touch) becomes 1.
    /// </summary>
    public static byte Calculate(byte range, byte rangePerLevel, byte targetArea, byte casterLevel)
    {
        var result = unchecked((byte)(range + rangePerLevel * casterLevel));
        return result == 255 || (result == 0 && targetArea != 0) ? (byte)1 : result;
    }
}
