using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Core.Temple;

namespace ChampionsOfKrynn.Core.Characters;

/// <summary>A Paladin's Lay on Hands and cure disease on the character sheet (viewchar.pas:CanHeal, CanCure, PaladinLayOnHands, PaladinCureDisease).</summary>
// The Lay on Hands rules are shared (Krynn.Core.Characters.PaladinRules, with the decision that CoK follows DKK).
public static class PaladinCharacterService
{
    private const int PaladinClassIndex = 3;

    /// <summary>DKK ViewChar.CanHeal: a Paladin, okay, out of combat, who has not laid on hands today (effect 109).</summary>
    public static bool CanHeal(Character character, bool inCombat = false)
    {
        ArgumentNullException.ThrowIfNull(character);
        return PaladinRules.CanLayOnHands(character.Identity.CharacterClass == CharacterClass.Paladin, character.Status, inCombat,
            character.HasEffect(KnownEffectIds.GenericNoOpOneHundredNine));
    }

    /// <summary>ViewChar.CanCure: a Paladin, okay, out of combat, with a cure left this week.</summary>
    public static bool CanCure(Character character, bool inCombat = false)
    {
        ArgumentNullException.ThrowIfNull(character);
        return PaladinRules.CanCureDisease(
            character.Identity.CharacterClass == CharacterClass.Paladin, character.Progression.ClassLevels[PaladinClassIndex],
            character.Status, inCombat,
            character.Effects.Count(effect => effect.Id == KnownEffectIds.RecalcLevelBucket));
    }

    /// <summary>
    /// DKK ViewChar.PaladinLayOnHands: the target is healed by twice the Paladin's level, and the Paladin cannot do it again for a day.
    /// True when the target's hit points rose (a target at its maximum is "unaffected").
    /// </summary>
    public static bool LayOnHands(Character paladin, Character target)
    {
        ArgumentNullException.ThrowIfNull(paladin);
        ArgumentNullException.ThrowIfNull(target);
        var healed = NoncombatHitPointRestoration.Restore(target, PaladinRules.LayOnHandsHitPoints(paladin.Progression.ClassLevels[PaladinClassIndex]), onlyWhenHurt: true);
        paladin.AddEffect(new ActiveEffect(KnownEffectIds.GenericNoOpOneHundredNine, PaladinRules.LaidOnHandsMinutes, 0, 0));
        return healed;
    }

    /// <summary>
    /// The temple's Cure Disease on the target, which spends one of the week's cures. True when there was a disease.
    /// </summary>
    public static bool CureDisease(Character paladin, Character target)
    {
        ArgumentNullException.ThrowIfNull(paladin);
        ArgumentNullException.ThrowIfNull(target);
        var diseased = TempleService.HasTreatableCondition(target, TempleServiceKind.CureDisease);
        TempleService.CureDisease(target);
        paladin.AddEffect(new ActiveEffect(KnownEffectIds.RecalcLevelBucket, PaladinRules.CureWaitMinutes, 0, 0));
        return diseased;
    }
}
