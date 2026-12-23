using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;

namespace DeathKnightsOfKrynn.Core.Combat;

/// <summary>The poison and regeneration handlers (effhndlr.pas, DKK).</summary>
// Unimplemented: the "healed" announcement of Constitution regeneration (CharHlp.AnnounceHealStatus, charhlp.pas:1353-1363) and the
// roster redraw of Slow poison hit outside a fight; Drain one (67) and Drain two (68) with DrainLevels (effhndlr.pas:1253-1347), which need the class progression table, AdjustLevelHitPoints,
// RecalcClassStats and the spell lists; the messages and pauses ("poisoned", "killed", the collapse text).
internal static class PoisonEffectHandlers
{
    private const byte SlowPoisonHit = 15;
    private const byte SlowPoisonEnd = 22;
    private const byte ConstitutionRegeneration = 62;
    private const byte Poisoned = 55;
    private const byte PoisonAttack = 64;
    private const byte RegenerateThree = 84;
    private const byte StrongPoisonAttack = 86;
    private const byte PoisonSaveBonus = 116;

    public static void Register(EffectEngine engine)
    {
        engine.Register(SlowPoisonHit, SlowPoisonHitHandler);
        engine.Register(SlowPoisonEnd, SlowPoisonEndHandler);
        engine.Register(ConstitutionRegeneration, ConstitutionRegenerationHandler);
        engine.Register(PoisonAttack, (engine, call) => PoisonTarget(engine, call.Creature, 0));
        engine.Register(RegenerateThree, RegenerateThreeHandler);
        engine.Register(StrongPoisonAttack, (engine, call) => PoisonTarget(engine, call.Creature, -2));
    }

    // EffPoisoned (1159-1160) is empty: the effect is only a mark that SlowPoisonEnd looks for, so it has no handler here.

    // PoisonTarget (1209-1225): in combat, the target saves (type 0) or dies of the poison, unless it has immunity flag $08.
    // A target with effect 116 saves with its strength added (a negative modifier becomes 0 first); without it the modifier is
    // sent as it is, a ShortInt cast to a Byte.
    // SOURCE DEFECT (C# requirement): the source dereferences a nil target (1213-1218); C# does nothing for a creature with none.
    private static void PoisonTarget(EffectEngine engine, RoundCreature creature, sbyte saveModifier)
    {
        if (!engine.Combat.InCombat || creature.Target is not { } target)
        {
            return;
        }

        if (EffectEngine.Find(target, PoisonSaveBonus) is { } bonus)
        {
            saveModifier = saveModifier < 0 ? (sbyte)0 : unchecked((sbyte)(saveModifier + bonus.Strength));
        }

        if (!engine.Services.RollSavingThrow(target, 0, unchecked((byte)saveModifier)) &&
            (target.Character.Identity.ImmunityFlags & 0x08) == 0)
        {
            engine.Messages.CreatureMessage(target, CombatMessageText.Poisoned, false);
            engine.Messages.Pause();
            EffectEngine.AddEffect(target, Poisoned, 0, 255, false);
            engine.KillCreature(target, CreatureStatus.Dead);
        }
    }

    // EffSlowPoisonHit (811-820): each tick puts the effect back for 10 minutes (the lock is set while a slow poison ends) and costs
    // the creature 1 hit point, unless it has only 1 left; the damage is of no element and is not saved against.
    private static void SlowPoisonHitHandler(EffectEngine engine, EffectCall call)
    {
        if (engine.AddEffectIfNoLock(call.Creature, SlowPoisonHit, call.Node?.Strength ?? 0, 10) &&
            call.Creature.Character.HitPoints.Current > 1)
        {
            engine.State.ElementMask = 0;
            engine.InflictNonWeaponDamage(call.Creature, 1, 0, false);
        }
    }

    // EffConRegeneration (1192-1197): each tick puts the effect back for 60 minutes and heals 1 hit point.
    private static void ConstitutionRegenerationHandler(EffectEngine engine, EffectCall call)
    {
        if (engine.AddEffectIfNoLock(call.Creature, ConstitutionRegeneration, call.Node?.Strength ?? 0, 60))
        {
            engine.RestoreHitPoints(call.Creature, 1, true);
        }
    }

    // EffSlowPoisonEnd (864-872): a creature still poisoned collapses; the slow poison hit effect goes, with the lock set so that
    // its removal does not add it again.
    private static void SlowPoisonEndHandler(EffectEngine engine, EffectCall call)
    {
        if (EffectEngine.Find(call.Creature, Poisoned) is not null)
        {
            engine.KillCreature(call.Creature, CreatureStatus.Unconscious, CombatMessageText.PoisonCollapse);
        }

        engine.State.EffectLock = 1;
        engine.RemoveEffect(call.Creature, SlowPoisonHit);
        engine.State.EffectLock = 0;
    }

    // EffRegenerateThree (1543-1550): 3 hit points a tick, up to the maximum.
    private static void RegenerateThreeHandler(EffectEngine engine, EffectCall call)
    {
        var hitPoints = call.Creature.Character.HitPoints;
        if (hitPoints.Current < hitPoints.Maximum)
        {
            var healed = unchecked((byte)(hitPoints.Current + 3));
            call.Creature.Character.HitPoints = hitPoints.With(_w => { _w.Current = healed > hitPoints.Maximum ? hitPoints.Maximum : healed; });
        }
    }
}
