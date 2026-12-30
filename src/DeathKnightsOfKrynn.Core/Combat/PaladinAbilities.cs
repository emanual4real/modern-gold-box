using ModernGoldBox.Core.Magic;
using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;

namespace DeathKnightsOfKrynn.Core.Combat;

/// <summary>viewchar.pas (DKK): CanHeal, CanCure, PaladinLayOnHands and PaladinCureDisease.</summary>
// Unimplemented: the "Heal whom?" and "Cure whom?" choices (CharHlp.SelectChar, the callers pass the chosen creature), the "feels
// better" and "is unaffected" messages, and the redraw of the sheet.
public static class PaladinAbilities
{
    private const int PaladinClass = 3;

    /// <summary>ViewChar.CanHeal: a paladin that is okay, out of a fight, and has not laid on hands today (effect 109).</summary>
    public static bool CanHeal(DeathKnightsCharacter character, bool inCombat) =>
        PaladinRules.CanLayOnHands(character.Identity.CharacterClass == CharacterClass.Paladin, character.Status, inCombat,
            CharacterRules.HasEffect(character, PaladinRules.LaidOnHandsEffect) is not null);

    /// <summary>ViewChar.CanCure: a paladin that is okay, out of a fight, with a cure left this week.</summary>
    // DECIDED (user, 2026-12-29): the cures are counted from effect 110, not the record's cureAbility (viewchar.pas:1195),
    // which nothing sets for a new paladin.
    public static bool CanCure(DeathKnightsCharacter character, bool inCombat) =>
        PaladinRules.CanCureDisease(
            character.Identity.CharacterClass == CharacterClass.Paladin, character.Progression.ClassLevels[PaladinClass],
            character.Status, inCombat, character.Effects.Count(effect => effect.Id == PaladinRules.CureUsedEffect));

    /// <summary>
    /// ViewChar.PaladinLayOnHands: the chosen creature (null when the choice is cancelled, which does nothing) is healed by twice the
    /// paladin's level, and the paladin cannot do it again for 1440 minutes (effect 109). True when the hit points rose.
    /// </summary>
    public static bool LayOnHands(EffectEngine engine, RoundCreature paladin, RoundCreature? target)
    {
        if (target is null)
        {
            return false;
        }

        var healed = engine.RestoreHitPoints(target, PaladinRules.LayOnHandsHitPoints(paladin.Character.Progression.ClassLevels[PaladinClass]), true);
        EffectEngine.AddEffect(paladin, PaladinRules.LaidOnHandsEffect, PaladinRules.LaidOnHandsMinutes, 0, false);
        return healed;
    }

    /// <summary>
    /// ViewChar.PaladinCureDisease: the chosen creature (null when the choice is cancelled) loses its diseases, and one of
    /// the week's cures is spent. True when there was one.
    /// </summary>
    // DECIDED (user, 2026-12-29): viewchar.pas:1222-1234 does nothing with the answer. DKK's temple cures no disease
    // either (temple.pas:40), so this removes those the games share, as a character brought from CoK may have one.
    public static bool CureDisease(EffectEngine engine, RoundCreature paladin, RoundCreature? target)
    {
        ArgumentNullException.ThrowIfNull(engine);
        ArgumentNullException.ThrowIfNull(paladin);
        if (target is null)
        {
            return false;
        }

        var cured = engine.RemoveEffectWithMessage(target, (byte)EffectKind.Disease);
        if (engine.RemoveEffectWithMessage(target, (byte)EffectKind.DiseaseStrengthLoss))
        {
            cured = true;
            engine.RemoveEffect(target, (byte)EffectKind.DiseaseHitPointLoss);
            engine.RemoveEffect(target, (byte)EffectKind.Helpless);
            engine.RecalcAbility(target, 0);
        }

        EffectEngine.AddEffect(paladin, PaladinRules.CureUsedEffect, PaladinRules.CureWaitMinutes, 0, false);
        return cured;
    }
}
