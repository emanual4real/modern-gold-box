namespace ModernGoldBox.Core.Combat;

/// <summary>How many attacks a creature has in a round (cbtacts.pas: CoK 556-606, DKK 565-609; the same in both games).</summary>
public static class AttackRateRules
{
    /// <summary>The lowest rate of fire a launcher has, in half attacks.</summary>
    public const byte MinimumRateOfFire = 2;

    /// <summary>AttacksFromRate: half attacks to attacks; an odd round rounds half an attack up. The byte wraps, as Inc does.</summary>
    /// <param name="roundNumber">GDVars.roundNumber: the rounds completed, so 0 in the first round.</param>
    public static byte AttacksFromRate(byte rate, int roundNumber)
    {
        var adjusted = roundNumber % 2 != 0 ? unchecked((byte)(rate + 1)) : rate;
        return (byte)(adjusted / 2);
    }

    /// <summary>
    /// The end of RecalcAttacksLeft: the attacks a rate gives, no more than the ammunition held, and for a creature that has
    /// attacked no more than it had left.
    /// </summary>
    /// <param name="ammunition">The launcher's ammunition; null without one. 0 sets no limit, as in the source.</param>
    public static byte AttacksLeft(byte rate, int roundNumber, byte? ammunition, bool attacked, byte previous)
    {
        var attacks = AttacksFromRate(rate, roundNumber);
        if (ammunition is { } held and > 0 && held < attacks)
        {
            attacks = held;
        }
        return !attacked || attacks < previous ? attacks : previous;
    }
}
