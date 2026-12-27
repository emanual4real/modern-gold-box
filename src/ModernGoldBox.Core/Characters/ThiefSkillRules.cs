namespace ModernGoldBox.Core.Characters;

/// <summary>The thief skill rule the games share; each has its own tables.</summary>
public static class ThiefSkillRules
{
    /// <summary>A thief skill as the character keeps it: a total below 0 is 0.</summary>
    // DECIDED (user, 2026-12-26 for the Krynn games, 2026-12-27 for Pool of Radiance): DKK classcal.pas:262-275 and PoR
    // OVL23.PAS:124-139 store a total below 0 in a Byte, which wraps to about 250; CoK stores 0, as the port does.
    public static byte Stored(int value) => (byte)Math.Clamp(value, byte.MinValue, byte.MaxValue);
}
