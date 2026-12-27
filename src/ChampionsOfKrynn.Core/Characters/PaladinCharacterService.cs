using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;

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

    /// <summary>
    /// DKK ViewChar.CanCure asks for a cure ability above zero (types.pas:145 cureAbility). CoK's character record has no such field
    /// (CoK types.pas), so nothing gives a Paladin a cure ability and Cure is never offered.
    /// </summary>
    // Unimplemented: Cure for CoK, because the CoK record has no cureAbility (DKK sets it only when effect 114's handler is removed,
    // effhndlr.pas:1749-1753, and DKK's PaladinCureDisease then does nothing: a source defect kept there).
    public static bool CanCure(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);
        return false;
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

    public static void CureDisease(Character character) =>
        ArgumentNullException.ThrowIfNull(character);
}
