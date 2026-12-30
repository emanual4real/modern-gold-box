namespace ModernGoldBox.Core.Characters;

/// <summary>A character's class or classes, as far as its share of experience depends on them.</summary>
public enum ExperienceClass
{
    Other,
    Cleric,
    Fighter,
    Paladin,
    Ranger,
    MagicUser,
    Thief,
    TwoClasses,
    ThreeClasses,
}

/// <summary>The Krynn games' share of experience (postcbt.pas:AwardExperience), which Pool of Radiance uses too.</summary>
public static class ExperienceShareRules
{
    /// <summary>
    /// What a member gets of the share. A single class with high prime requisites gets a tenth more, two classes half and
    /// three a third.
    /// </summary>
    // The cleric's Wisdom threshold is one below the others, in both sources.
    public static long Gain(ExperienceClass which, long share, int strength, int intelligence, int wisdom, int dexterity)
    {
        var bonus = share + (share / 10);
        return which switch
        {
            ExperienceClass.Cleric => wisdom > 14 ? bonus : share,
            ExperienceClass.Fighter => strength > 15 ? bonus : share,
            ExperienceClass.Paladin => strength > 15 && wisdom > 15 ? bonus : share,
            ExperienceClass.Ranger => strength > 15 && intelligence > 15 && wisdom > 15 ? bonus : share,
            ExperienceClass.MagicUser => intelligence > 15 ? bonus : share,
            ExperienceClass.Thief => dexterity > 15 ? bonus : share,
            ExperienceClass.TwoClasses => share / 2,
            ExperienceClass.ThreeClasses => share / 3,
            _ => share,
        };
    }
}
