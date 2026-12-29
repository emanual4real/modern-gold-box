using ModernGoldBox.Core.Magic;
namespace ModernGoldBox.Core.Magic;

/// <summary>
/// magic.pas:SpellDispelMagic's odds, for an effect or a cloud: 50, plus 5 a caster level above its level and minus 2 a level below.
/// </summary>
// DECIDED (user, 2026-12-25): a cloud takes this too, against the level it was cast at, in both games. DKK (magic.pas:1778-1780) and DQK
// (spellfx.c dispel_roll) take the "below" case from what a spell last charged instead of the cloud's level, a source defect fixed here.
// CoK (magic.pas:1618-1630) compared with the cloud owner's current mage level.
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
