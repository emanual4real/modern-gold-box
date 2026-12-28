namespace ModernGoldBox.Core.Characters;

/// <summary>
/// One step of an ability in Modify Character (CoK and DKK chargen.pas:ModifyCharacterMenu, PoR OVL16.PAS:ModifyCharacter):
/// an 18 strength's percentile is gained past the maximum, and lost before the score.
/// </summary>
public static class AbilityStepRules
{
    /// <summary>The score one up, kept at <paramref name="maximum"/>.</summary>
    /// <param name="percentileMaximum">The highest percentile the character can have, 0 for an ability but strength and a
    /// character of no fighting class.</param>
    public static int Raise(int score, int maximum, int percentileMaximum, ref byte percentile)
    {
        var raised = score + 1;
        if (raised <= maximum)
        {
            return raised;
        }
        if (raised > 18 && percentileMaximum > percentile)
        {
            percentile++;
        }
        return maximum;
    }

    /// <summary>The score one down, kept at <paramref name="minimum"/>; a percentile goes down first, the score kept.</summary>
    /// <param name="percentile">The strength's percentile; 0 for another ability.</param>
    public static int Lower(int score, int minimum, ref byte percentile)
    {
        if (percentile > 0)
        {
            percentile--;
            return Math.Max(score, minimum);
        }
        return Math.Max(score - 1, minimum);
    }
}
