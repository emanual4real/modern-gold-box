namespace ModernGoldBox.Core.Characters;

/// <summary>The ages of a race above which a character counts as a young adult, middle aged, old and venerable.</summary>
public readonly record struct AgeBrackets(int Young, int Middle, int Old, int Venerable);

/// <summary>
/// What a new character's age does to the rolled scores, before the race's limits and the class's minimums (CoK and DKK
/// chargen.pas:CreateCharacterMenu, PoR OVL16.PAS:740-826). The abilities are numbered 0 to 5: Strength, Intelligence,
/// Wisdom, Dexterity, Constitution, Charisma.
/// </summary>
public static class AbilityAgeRules
{
    public static int Adjust(int ability, int score, int age, AgeBrackets brackets)
    {
        var (young, middle, old, venerable) = brackets;
        switch (ability)
        {
            case 0:
                // Each step is taken only while the score is above 0.
                score += score > 0 && young < age ? 1 : 0;
                score -= score > 0 && middle < age ? 1 : 0;
                score -= score > 0 && old < age ? 2 : 0;
                score -= score > 0 && venerable < age ? 1 : 0;
                return score;
            case 1:
                return score + (middle < age ? 1 : 0) + (venerable < age ? 1 : 0);
            case 2:
                return score - (young >= age ? 1 : 0) + (middle < age ? 1 : 0) + (old < age ? 1 : 0)
                    + (venerable < age ? 1 : 0);
            case 3:
                return score - (old < age ? 2 : 0) - (venerable < age ? 1 : 0);
            case 4:
                return score - (middle < age ? 1 : 0) - (old < age ? 1 : 0) - (venerable < age ? 1 : 0);
            default:
                return score;
        }
    }
}
