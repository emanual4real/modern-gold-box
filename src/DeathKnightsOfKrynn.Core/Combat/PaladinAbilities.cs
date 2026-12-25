using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;

namespace DeathKnightsOfKrynn.Core.Combat;

/// <summary>viewchar.pas (DKK): CanHeal, CanCure, PaladinLayOnHands and PaladinCureDisease.</summary>
// Unimplemented: the "Heal whom?" and "Cure whom?" choices (CharHlp.SelectChar, the callers pass the chosen creature), the "feels
// better" and "is unaffected" messages, and the redraw of the sheet.
public static class PaladinAbilities
{
    private const byte LaidOnHands = 109;
    private const int PaladinClass = 3;

    /// <summary>ViewChar.CanHeal: a paladin that is okay, out of a fight, and has not laid on hands today (effect 109).</summary>
    public static bool CanHeal(DeathKnightsCharacter character, bool inCombat) =>
        character.Identity.CharacterClass == CharacterClass.Paladin && !inCombat && character.Status == CreatureStatus.Okay
        && CharacterRules.HasEffect(character, LaidOnHands) is null;

    /// <summary>ViewChar.CanCure: a paladin that is okay, out of a fight, with some cure ability left.</summary>
    public static bool CanCure(DeathKnightsCharacter character, bool inCombat) =>
        character.Identity.CharacterClass == CharacterClass.Paladin && !inCombat && character.Status == CreatureStatus.Okay
        && character.Identity.CureAbility > 0;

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

        var healed = engine.RestoreHitPoints(target, unchecked((byte)(paladin.Character.Progression.ClassLevels[PaladinClass] * 2)), true);
        EffectEngine.AddEffect(paladin, LaidOnHands, 1440, 0, false);
        return healed;
    }

    /// <summary>ViewChar.PaladinCureDisease: nothing.</summary>
    // SOURCE DEFECT: viewchar.pas PaladinCureDisease asks "Cure whom?", redraws the sheet and does nothing with the answer (its else branch is
    // empty), so a paladin's cure never cures anyone and never uses up its cure ability. Kept.
    public static void CureDisease(RoundCreature paladin, RoundCreature? target)
    {
    }
}
