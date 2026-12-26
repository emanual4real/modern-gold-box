namespace Krynn.Core.Knights;

/// <summary>What a knight's petition for the next order finds.</summary>
public enum KnightPetition
{
    /// <summary>Not a knight of the Crown or Sword: there is nothing to petition for.</summary>
    Unavailable,
    TooInexperienced,
    DoesNotQualify,
    MayBecome,
}

/// <summary>
/// CoK and DKK chargen.pas:KnightPromotionMenu and AdvanceKnightOrder. Each game gives its own experience table as
/// <c>experienceFor</c>: a progression row and a level, to the experience that level needs; 0 or less where there is none.
/// </summary>
public static class KnightPromotionRules
{
    /// <summary>CoK chargen.pas:1921-1977, DKK chargen.pas:1925-1975.</summary>
    public static KnightPetition Petition(
        int knightLevel, byte order, int experience, IReadOnlyList<int> baseScores, Func<int, int, int> experienceFor)
    {
        if (knightLevel <= 0 || order is not (1 or 2))
        {
            return KnightPetition.Unavailable;
        }

        var minimum = KnightRules.PetitionMinimumLevel(order);
        if (knightLevel < minimum || experience < experienceFor(KnightRules.PromotionExperienceRow(order), minimum))
        {
            return KnightPetition.TooInexperienced;
        }

        return KnightRules.MeetsPromotionRequirements(order, baseScores) ? KnightPetition.MayBecome : KnightPetition.DoesNotQualify;
    }

    /// <summary>
    /// CoK chargen.pas:1881-1904, DKK chargen.pas:1882-1909: whether moving to the next order costs the knight its last level,
    /// as its experience no longer reaches that level in the order it is leaving.
    /// </summary>
    public static bool LosesLevel(int knightLevel, byte order, int experience, Func<int, int, int> experienceFor) =>
        experienceFor(KnightRules.PromotionExperienceRow(order), knightLevel) > experience;

    /// <summary>
    /// The hit points the lost level takes: from the rolled total, and the Constitution adjustment on top of it from the maximum.
    /// Above level 9 a knight gained a fixed 2 with no adjustment (DKK chargen.pas:1896-1898; CoK's knights stop below it).
    /// </summary>
    public static (int Rolled, int Adjustment) LostLevelHitPoints(int knightLevel, int rolledHitPoints, Func<int> constitutionAdjustment) =>
        knightLevel > 9 ? (2, 0) : (rolledHitPoints / (knightLevel + 1), constitutionAdjustment());
}
