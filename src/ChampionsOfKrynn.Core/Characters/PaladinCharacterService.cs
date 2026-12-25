using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Characters;

/// <summary>A Paladin's Lay on Hands and cure disease on the character sheet (viewchar.pas:CanHeal, CanCure, PaladinLayOnHands, PaladinCureDisease).</summary>
// DECIDED (user, 2026-12-24): DKK's behavior for CoK (docs/krynn/dkk/compare/viewchar.md VC-1). CoK's source has stubs (viewchar.pas:1155-1191:
// CanHeal and CanCure return False, the procedures are empty); DKK's are real (DKK viewchar.pas:1179-1235).
public static class PaladinCharacterService
{
    private const int PaladinClassIndex = 3;
    private const ushort LayOnHandsMinutes = 1440;

    /// <summary>DKK ViewChar.CanHeal: a Paladin, okay, out of combat, who has not laid on hands today (effect 109).</summary>
    public static bool CanHeal(Character character, bool inCombat = false)
    {
        ArgumentNullException.ThrowIfNull(character);
        return character.Identity.CharacterClass == CharacterClass.Paladin && !inCombat && character.Status == CreatureStatus.Okay &&
            !character.HasEffect(KnownEffectIds.GenericNoOpOneHundredNine);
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
        var healed = RestoreHitPoints(target, paladin.Progression.ClassLevels[PaladinClassIndex] * 2, onlyIfHurt: true);
        paladin.AddEffect(new ActiveEffect(KnownEffectIds.GenericNoOpOneHundredNine, LayOnHandsMinutes, 0, 0));
        return healed;
    }

    public static void CureDisease(Character character) =>
        ArgumentNullException.ThrowIfNull(character);

    /// <summary>fxengine.pas:RestoreHitPoints (CoK 1058-1082; DKK 1086-): outside combat an unconscious or dying creature comes back in play.</summary>
    // SOURCE DEFECT: fxengine.pas:1067 keeps hpCur + hp in a Byte, so a total above 255 wraps before the maximum caps it. Lay on Hands
    // heals at most 2 x level, and a creature above 255 hit points does not exist, so the wrap cannot show here; the sum is not wrapped.
    internal static bool RestoreHitPoints(Character target, int hitPoints, bool onlyIfHurt)
    {
        if (target.Status is not (CreatureStatus.Okay or CreatureStatus.Animated or CreatureStatus.Unconscious or CreatureStatus.Dying))
        {
            return false;
        }
        if (onlyIfHurt && target.CurrentHitPoints >= target.MaximumHitPoints)
        {
            return false;
        }
        target.CurrentHitPoints = (byte)Math.Min(target.MaximumHitPoints, target.CurrentHitPoints + hitPoints);
        if (!target.InPlay)
        {
            if (target.Status == CreatureStatus.Dying)
            {
                target.Status = CreatureStatus.Unconscious;
            }
            if (target.Status == CreatureStatus.Unconscious)
            {
                target.Status = CreatureStatus.Okay;
                target.InPlay = true;
            }
        }
        return true;
    }
}
