namespace ChampionsOfKrynn.Core.Magic;

public static class DispelMagicRules
{
    public static byte Chance(
        int casterLevel,
        int effectLevel)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(
            casterLevel);
        ArgumentOutOfRangeException.ThrowIfNegative(
            effectLevel);
        var chance = casterLevel > effectLevel
            ? 50 + (casterLevel - effectLevel) * 5
            : casterLevel < effectLevel
                ? 50 - (effectLevel - casterLevel) * 2
                : 50;
        // SOURCE DEFECT: spellTemp1 is a Byte in gdvars.pas.
        return unchecked((byte)chance);
    }

    public static bool RollsSuccess(
        int casterLevel,
        int effectLevel,
        int roll)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(
            roll,
            1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(
            roll,
            100);
        return roll <= Chance(
            casterLevel,
            effectLevel);
    }
}
