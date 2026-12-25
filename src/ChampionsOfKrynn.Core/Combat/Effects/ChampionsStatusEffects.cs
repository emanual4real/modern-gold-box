using ChampionsOfKrynn.Core.Characters;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Combat;
using ModernGoldBox.Core.Magic;

namespace ChampionsOfKrynn.Core.Combat.Effects;

/// <summary>CoK's own handlers that act on the condition of a creature, and those that raise or change one that fell (effhndlr.pas).</summary>
internal static class ChampionsStatusEffects
{
    private const byte RevivedHitPoints = 20;

    public static void Register(ChampionsEffectEngine engine)
    {
        // EffHelpless (734-740) for effect 51 and EffEndActions (1989-1995).
        engine.Register(EffectKind.Effect51, EndActions);
        engine.Register(EffectKind.Stunned, EndActions);

        // DECIDED (user, 2026-12-21): the panel of a silenced creature says "(Silenced)"; EffSilence (916-922) keeps no such mark.
        engine.RegisterAfterShared(EffectKind.Silence, call => call.Creature.SilenceBlocked = true);

        // EffRenewInvisibility (1326-1329) and EffLastingInvisibility (2022-2025).
        engine.Register(
            EffectKind.RenewInvisibility,
            (_, call) => ChampionsEffectEngine.Add(call.Creature, EffectKind.Invisible, 1, 12));
        engine.Register(
            EffectKind.LastingInvisibility,
            (_, call) => ChampionsEffectEngine.Add(call.Creature, EffectKind.Invisible, 255, 255));
        engine.Register(EffectKind.PaladinCureReset, RecalcLevelBucket);
        engine.Register(EffectKind.FrightenAllEnemies, FrightenAllEnemies);
        engine.Register(EffectKind.ReviveAsMad, ReviveAsMad);
        engine.Register(EffectKind.AnimateDeadTransformation, AriseInNewForm);
        engine.Register(EffectKind.TransformationEnd, EndTransformation);
    }

    private static void EndActions(ChampionsEffectEngine engine, EffectCall<CombatantState> call) =>
        engine.Host.EndActions(call.Creature);

    // EffRecalcLevelBucket (2029-2035).
    private static void RecalcLevelBucket(ChampionsEffectEngine engine, EffectCall<CombatantState> call)
    {
        if (call.Removed)
        {
            CharacterDerivedStatCalculator.RecalculateLevelBucket(call.Creature.Character);
        }
    }

    // EffFrightenAllEnemies (1838-1865): every creature of the other side without effect 92, 111 or 119 is frightened: one of level 0 to
    // 3 is terrified and flees; any other that fails a type 4 save fights at 1 less.
    private static void FrightenAllEnemies(ChampionsEffectEngine engine, EffectCall<CombatantState> call)
    {
        foreach (var target in engine.Host.Party.Where(target => target.Side != call.Creature.Side).ToList())
        {
            if (ChampionsEffectEngine.Has(target, EffectKind.ImmuneFear) ||
                ChampionsEffectEngine.Has(target, EffectKind.Fear) ||
                ChampionsEffectEngine.Has(target, EffectKind.MinusOneAttack))
            {
                continue;
            }

            if (target.Character.Progression.HighestLevel is >= 0 and <= 3)
            {
                engine.AddEffectWithMessage(target, (byte)EffectKind.Fear, 0, 255, true, true, false, "is terrified");
                if (ChampionsEffectEngine.Has(target, EffectKind.Fear))
                {
                    target.Character.Runtime.QuickFight = 1;
                    if (target.Character.Identity.Npc <= 0x7F)
                    {
                        target.Character.Identity.SetNpc(0xB3);
                    }

                    target.Target = null;
                    target.Panicked = true;
                }
            }
            else if (!engine.Host.RollSavingThrow(target, 4, 0))
            {
                engine.AddEffectWithMessage(target, (byte)EffectKind.MinusOneAttack, 0, 255, true, true, false, "is afraid");
            }
        }
    }

    // EffReviveAsMad (860-875).
    private static void ReviveAsMad(ChampionsEffectEngine engine, EffectCall<CombatantState> call)
    {
        var creature = call.Creature;
        if (!Revive(engine, creature, "goes mad!"))
        {
            return;
        }

        ChampionsEffectEngine.Add(creature, EffectKind.AnimateDeadTransformation, 0, 255);
        ChampionsEffectEngine.Add(creature, EffectKind.BurstAroundSelf, 0, 255);
        ChampionsEffectEngine.Add(creature, EffectKind.CombatBonus, 0, 255);
        ChampionsEffectEngine.Add(creature, EffectKind.TransformationEnd, 6, 255, onRemove: true);
        engine.RemoveEffect(creature, (byte)EffectKind.ReviveAsMad, call.Node);
        creature.Character.Spells.ClearMemorized();
    }

    // EffTransformOnDeath (1037-1054).
    // SOURCE DEFECT: the explosion (60) is added without its handler on removal (1043), so it never goes off by itself: the three minutes
    // run out and nothing happens.
    private static void AriseInNewForm(ChampionsEffectEngine engine, EffectCall<CombatantState> call)
    {
        var creature = call.Creature;
        if (!Revive(engine, creature, "Arises in a new form"))
        {
            return;
        }

        ChampionsEffectEngine.Add(creature, EffectKind.CancelDamage, 0, 255);
        ChampionsEffectEngine.Add(creature, EffectKind.ExplodeOnEnd, 3, 255);
        ChampionsEffectEngine.Add(creature, EffectKind.ZapAdjacentEnemy, 0, 255);
        engine.Remove(creature, EffectKind.AnimateDeadTransformation);
        engine.Remove(creature, EffectKind.BlindBreathOrBolt);
        engine.Remove(creature, EffectKind.BurstAroundSelf);
        engine.Remove(creature, EffectKind.CombatBonus);
        engine.Remove(creature, EffectKind.TransformationEnd);
    }

    // EffEndTransformation (1338-1348).
    private static void EndTransformation(ChampionsEffectEngine engine, EffectCall<CombatantState> call)
    {
        if (!call.Removed)
        {
            return;
        }

        var creature = call.Creature;
        ChampionsEffectEngine.Add(creature, EffectKind.CancelDamage, 0, 255);
        ChampionsEffectEngine.Add(creature, EffectKind.ExplodeOnEnd, 3, 255, onRemove: true);
        engine.Remove(creature, EffectKind.BlindBreathOrBolt);
        engine.Remove(creature, EffectKind.AnimateDeadTransformation);
        engine.Remove(creature, EffectKind.BurstAroundSelf);
        engine.Remove(creature, EffectKind.CombatBonus);
    }

    // The start of both handlers with ReviveDeadCreature (fxengine.pas:1084-1104): a creature that is not okay is set okay and in play,
    // and gets its hit points when its cell is free.
    // Unimplemented: the view is not centered on the creature (fxengine.pas:1093-1098).
    private static bool Revive(ChampionsEffectEngine engine, CombatantState creature, string message)
    {
        if (creature.Character.Status == CreatureStatus.Okay)
        {
            return false;
        }

        creature.Character.Status = CreatureStatus.Okay;
        creature.Character.InPlay = true;
        if (!engine.Session.TryRestoreToArena(creature, moving: true))
        {
            return false;
        }

        creature.Character.CurrentHitPoints = RevivedHitPoints;
        engine.Messages.NameAnimation(creature, true, message);
        return true;
    }
}
