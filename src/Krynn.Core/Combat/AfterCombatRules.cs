using Krynn.Core.Characters;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Combat;

namespace Krynn.Core.Combat;

/// <summary>postcbt.pas: the rules both games settle a fight by (DetermineLootExp, AwardExperience, DetermineCombatResults).</summary>
public static class AfterCombatRules
{
    public static bool IsAlive(CreatureStatus status, bool inPlay) =>
        inPlay || status is CreatureStatus.Unconscious or CreatureStatus.Running or CreatureStatus.Dying;

    /// <summary>In play and not animated: the member gets experience and is in the divisor.</summary>
    public static bool EarnsExperience(CreatureStatus status, bool inPlay) => inPlay && status != CreatureStatus.Animated;

    /// <summary>
    /// The experience of the pooled steel, gems and jewelry and of the magical items: 2, 250 and 2,200 a coin and 400 a plus.
    /// </summary>
    public static long TreasureExperience(long steel, long gems, long jewelry, IEnumerable<int> itemPluses)
    {
        ArgumentNullException.ThrowIfNull(itemPluses);
        return steel * 2 + gems * 250 + jewelry * 2200 + itemPluses.Where(plus => plus > 0).Sum(plus => plus * 400L);
    }

    /// <summary>
    /// postcbt.pas:AwardExperience: what a member of this class gets of the share. A single class with high prime requisites
    /// gets a tenth more, two classes half and three a third; a Knight has no prime requisite.
    /// </summary>
    public static long MemberExperience(CharacterClass characterClass, Func<Ability, int> score, long share)
    {
        ArgumentNullException.ThrowIfNull(score);
        var which = characterClass switch
        {
            CharacterClass.Cleric => ExperienceClass.Cleric,
            CharacterClass.Fighter => ExperienceClass.Fighter,
            CharacterClass.Paladin => ExperienceClass.Paladin,
            CharacterClass.Ranger => ExperienceClass.Ranger,
            CharacterClass.Mage => ExperienceClass.MagicUser,
            CharacterClass.Thief => ExperienceClass.Thief,
            CharacterClass.ClericFighter or CharacterClass.ClericRanger or CharacterClass.ClericMage or CharacterClass.ClericThief
                or CharacterClass.FighterMage or CharacterClass.FighterThief or CharacterClass.MageThief => ExperienceClass.TwoClasses,
            CharacterClass.ClericFighterMage or CharacterClass.FighterMageThief => ExperienceClass.ThreeClasses,
            _ => ExperienceClass.Other,
        };
        return ExperienceShareRules.Gain(
            which, share, score(Ability.Strength), score(Ability.Intelligence), score(Ability.Wisdom), score(Ability.Dexterity));
    }
}
