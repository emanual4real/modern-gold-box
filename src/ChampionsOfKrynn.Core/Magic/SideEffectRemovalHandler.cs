using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Combat;

namespace ChampionsOfKrynn.Core.Magic;

internal static class SideEffectRemovalHandler
{
    public static bool CanHandle(EffectId id) =>
        id == KnownEffectIds.ClearStinkingCloud ||
        id == KnownEffectIds.Charm ||
        id == KnownEffectIds.ConfusedBerserk ||
        id == KnownEffectIds.Berserk ||
        id == KnownEffectIds.RecalcLevelBucket ||
        id == KnownEffectIds.SpiritualHammer ||
        id == KnownEffectIds.Fear ||
        id == KnownEffectIds.Silence ||
        id == KnownEffectIds.Coughing ||
        IsCombatActionEffect(id) ||
        id == KnownEffectIds.AttackPenaltyTwo ||
        id == KnownEffectIds.AttackPenaltyOne ||
        id == KnownEffectIds.RenewInvisibility ||
        id == KnownEffectIds.LastingInvisibility ||
        id == KnownEffectIds.EndTransformation ||
        id == KnownEffectIds.ExplodeOnRemoval;

    public static bool TryApply(Character character, EffectId id, byte strength)
    {
        if (id == KnownEffectIds.ClearStinkingCloud)
        {
            return true;
        }

        if (id == KnownEffectIds.Charm)
        {
            character.Runtime.Hostile = (sbyte)((strength & 0x40) / 64);
            if (character.Identity.Npc == 0xB3)
            {
                character.Identity.SetNpc(0);
                character.Runtime.QuickFight = 0;
            }
            return true;
        }

        if (id == KnownEffectIds.ConfusedBerserk)
        {
            if (character.Identity.Npc == 0xB3)
                character.Identity.SetNpc(0);
            character.Runtime.Hostile = unchecked((sbyte)strength);
            return true;
        }

        if (id == KnownEffectIds.Berserk)
        {
            if (character.Identity.Npc == 0xb3)
            {
                character.Identity.SetNpc(0);
                character.Runtime.QuickFight = 0;
            }
            character.Runtime.Hostile = 0;
            return true;
        }

        if (id == KnownEffectIds.RecalcLevelBucket)
        {
            CharacterDerivedStatCalculator.RecalculateLevelBucket(character);
            return true;
        }

        if (id == KnownEffectIds.SpiritualHammer)
        {
            // effhndlr.pas:951-952. RecalcStats (line 982) needs the item
            // catalog, so it is the outer layer's
            // (EffectHandlerDispatcher.RemovalNeedsOuterLayer).
            SpiritualHammerService.RemoveItem(character);
            return true;
        }

        // effhndlr.pas:2037-2046. combatAddr^.turned := 0 (line 2044) is
        // the combat layer's (CombatEffectLifecycleService.ApplyRemoval).
        // SOURCE DEFECT: outside combat combatAddr is nil or stale; C# has
        // no such pointer, so nothing is written there.
        if (id == KnownEffectIds.Fear)
        {
            if (character.Identity.Npc == 0xB3)
            {
                character.Identity.SetNpc(0);
                character.Runtime.QuickFight = 0;
            }
            return true;
        }

        // Effects 27, 31, 51, 52, 53 and 106 (EffHelpless, EffEndActions;
        // effhndlr.pas:734-740, 1989-1995) ignore `removed` and call
        // CharHlp.EndActions (charhlp.pas:1439-1446), which writes
        // combatAddr^. Combat removals end the combatant's actions in
        // CombatEffectLifecycleService.ApplyRemoval. Camp, temple, dispel
        // and camp-death removals have no combatant.
        // SOURCE DEFECT (charhlp.pas:1440-1443): outside combat combatAddr
        // is nil or stale, so the source writes through a bad pointer;
        // C# has no such write, so the port runs no combatant step there.
        // EffectHandlerDispatcher.RemovalNeedsOuterLayer flags these ids
        // for the combat layer; NoncombatRemovalNeedsOuterLayer does not.
        // A removal outside combat reads EffectRemovalResult
        // .NoncombatHandlerIncomplete (the character view out of combat)
        // or AgedEffect.HandlerIncomplete from camp aging, both of which
        // report them complete.
        // Silence (effhndlr.pas:916-922) and Coughing write combatAddr^
        // (itemUseAllowed, castOk), nil or stale outside combat: SOURCE
        // DEFECT, so nothing is ported here; the combat adapter is
        // CombatEffectLifecycleService.ApplyRemoval.
        if (id == KnownEffectIds.Silence ||
            id == KnownEffectIds.Coughing ||
            IsCombatActionEffect(id))
        {
            return true;
        }

        // effhndlr.pas:2099-2107 EffAttackPenaltyTwo/One ignore the removed
        // flag, so a removal takes 2 or 1 from the global gAttackRoll, not
        // from the creature. Every attack roll overwrites it first
        // (fxengine.pas:552, 568); its only other reader, EffDisplaced's
        // 'gAttackRoll = 0' test (effhndlr.pas:1889), runs for condition 8
        // at combat start right after combatst.pas:836 resets it, with no
        // effect removal in between (combatst.pas:836-860), and for
        // condition 16 after a roll. So the removal changes nothing
        // observable and the port keeps no gAttackRoll. Only effect 119 is
        // added with onRemove set (effhndlr.pas:1864); effect 118 is added
        // without it (line 1762).
        if (id == KnownEffectIds.AttackPenaltyTwo ||
            id == KnownEffectIds.AttackPenaltyOne)
        {
            return true;
        }

        if (id == KnownEffectIds.RenewInvisibility)
        {
            character.AddEffect(new(
                KnownEffectIds.Invisibility,
                1,
                12,
                0));
            return true;
        }

        if (id == KnownEffectIds.LastingInvisibility)
        {
            character.AddEffect(new(
                KnownEffectIds.Invisibility,
                255,
                255,
                0));
            return true;
        }

        if (id == KnownEffectIds.EndTransformation)
        {
            character.AddEffect(new(KnownEffectIds.CancelDamage, 0, 255, 0));
            character.AddEffect(new(KnownEffectIds.ExplodeOnRemoval, 3, 255, 1));
            character.RemoveEffect(new(EffectKind.BlindBreathOrBolt));
            character.RemoveEffect(KnownEffectIds.Animated);
            character.RemoveEffect(new(EffectKind.BurstAroundSelf));
            character.RemoveEffect(new(EffectKind.CombatBonus));
            return true;
        }

        if (id == KnownEffectIds.ExplodeOnRemoval)
        {
            character.Status = CreatureStatus.Gone;
            character.InPlay = false;
            return true;
        }

        return false;
    }

    private static bool IsCombatActionEffect(EffectId id) =>
        id.ChampionsNumber is 27 or 31 or 51 or 52 or 53 or 106;
}
