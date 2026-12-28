namespace ModernGoldBox.Core.Scripting;

/// <summary>What the games' scripts work out about a party, the same way in each.</summary>
public static class ScriptPartyRules
{
    /// <summary>
    /// The lowest, highest and average of a value over the party (CoK and DKK eclvm.pas:EclCheckParty, PoR
    /// OVL03.PAS:ScanPartyCommand).
    /// </summary>
    // SOURCE DEFECT (C# requirement): the sources divide by the number of members, which is a run-time error for none; here
    // no members give the starting lowest of 255, a highest of 0 and an average of 0.
    public static (byte Lowest, byte Highest, byte Average) Spread(IEnumerable<byte> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        byte lowest = 255, highest = 0;
        var sum = 0;
        var count = 0;
        foreach (var value in values)
        {
            lowest = Math.Min(lowest, value);
            highest = Math.Max(highest, value);
            sum += value;
            count++;
        }
        return (lowest, highest, count == 0 ? (byte)0 : (byte)(sum / count));
    }

    /// <summary>
    /// What one member adds to the party's strength (CoK eclvm.pas:EclPartyStrength, PoR
    /// OVL03.PAS:ComputePartyValueCommand).
    /// </summary>
    /// <param name="armor">The armor class as the games store it, 60 less the armor class.</param>
    /// <param name="toHit">The to-hit number as the games store it, 60 less the THAC0.</param>
    public static int Strength(int clericLevel, int mageLevel, int hitPoints, int armor, int toHit) =>
        ((clericLevel * 4) + hitPoints + (Math.Max(0, armor - 60) * 5) + (Math.Max(0, toHit - 39) * 5) + (mageLevel * 8)) / 10;

    /// <summary>
    /// Who is surprised, from a script's four numbers and two six-sided dice (CoK eclvm.pas:EclSurprise, PoR
    /// OVL03.PAS:RollSurpriseCommand).
    /// </summary>
    // SOURCE DEFECT: both sources set 3 for two dice within their numbers and then overwrite it with 2.
    public static byte Surprise(int first, int second, int third, int fourth, Func<int> roll)
    {
        ArgumentNullException.ThrowIfNull(roll);
        var needOne = fourth + 2 - first;
        var needTwo = second + 2 - third;
        var rollOne = roll();
        var rollTwo = roll();
        return rollTwo <= needTwo ? (byte)2 : rollOne <= needOne ? (byte)1 : (byte)0;
    }
}
