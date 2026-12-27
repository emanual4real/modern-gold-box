using Krynn.Core.Characters;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Combat;
using ModernGoldBox.Core.Magic;

namespace Krynn.Core.Combat.Effects;

/// <summary>
/// The shared handlers that change the damage of a hit, act on the creature hit, or hurt and heal over time (effhndlr.pas of both games).
/// </summary>
// SOURCE DEFECT (C# requirement): where a handler reads the target of a creature that has none, both sources dereference nil
// (undefined behavior); C# does nothing instead.
internal static class DamageEffects
{
    private const byte Poisoned = (byte)EffectKind.Poisoned;

    public static void Register<T>(KrynnEffectEngine<T> engine)
        where T : CombatCreature, IKrynnEffectSubject
    {
        engine.Register((byte)EffectKind.ParalyzingTouch, (e, call) => e.ParalyzeTarget(call.Creature, 100));
        engine.Register((byte)EffectKind.ParalyzeNonElves, ParalyzeNonElves);
        engine.Register((byte)EffectKind.ShockAttacker, ShockAttacker);
        engine.Register((byte)EffectKind.RangerBonusDamage, RangerBonusDamage);
        engine.Register((byte)EffectKind.BonusDamageVsType, BonusDamageVsType);
        engine.Register((byte)EffectKind.DamageEqualsHitPoints, DamageEqualsHitPoints);
        engine.Register((byte)EffectKind.PoisonAttack, (e, call) => e.PoisonTarget(call.Creature, 0));
        engine.Register((byte)EffectKind.StrongPoisonAttack, (e, call) => e.PoisonTarget(call.Creature, -2));
        engine.Register((byte)EffectKind.SlowPoisonHit, SlowPoisonHit);
        engine.Register((byte)EffectKind.SlowPoisonEnd, SlowPoisonEnd);
        engine.Register((byte)EffectKind.BurstAroundSelf, Immolate);
        engine.Register((byte)EffectKind.ConstitutionRegeneration, ConstitutionRegeneration);

        // EffEnfeeble (CoK 1016-1019), EffWeakened (DKK 947-950): a quarter off the damage.
        engine.Register(
            (byte)EffectKind.Enfeeble,
            (e, _) => e.State.CurrentDamage = (byte)(e.State.CurrentDamage - (e.State.CurrentDamage / 4)));
    }

    // EffGhoulPara (CoK 1880-1885, DKK 1572-1576): a hit that paralyzes a target that is not an elf (race above Qualinesti elf).
    private static void ParalyzeNonElves<T>(KrynnEffectEngine<T> engine, EffectCall<T> call)
        where T : CombatCreature, IKrynnEffectSubject
    {
        if (KrynnEffectEngine<T>.TargetOf(call.Creature) is { } target && target.Race > Race.QualinestiElf)
        {
            engine.ParalyzeTarget(call.Creature, 100);
        }
    }

    // EffZapAttacker (CoK 2048-2063, DKK 1767-1782): a creature that hits the one with the effect from an adjacent cell takes twice its
    // own damage as magical damage (no save); the damage and element in play are put back afterwards.
    // SOURCE DEFECT: the damage is a Byte, so twice it wraps.
    private static void ShockAttacker<T>(KrynnEffectEngine<T> engine, EffectCall<T> call)
        where T : CombatCreature, IKrynnEffectSubject
    {
        if (engine.State.CurrentCreature is not { } attacker || engine.Host.Distance(attacker, call.Creature) >= 2)
        {
            return;
        }

        var savedDamage = engine.State.CurrentDamage;
        var savedMask = engine.State.ElementMask;
        engine.State.ElementMask = 0x08;
        engine.Messages.CreatureMessage(attacker, engine.Texts.Zapped, true);
        engine.InflictNonWeaponDamage(attacker, unchecked((byte)(savedDamage * 2)), 0, false);
        engine.State.CurrentDamage = savedDamage;
        engine.State.ElementMask = savedMask;
    }

    // EffRangerDamageBonus (CoK 1982-1987, DKK 1677-1684): against a target of the kind flag $08, the ranger levels are added to the
    // damage.
    private static void RangerBonusDamage<T>(KrynnEffectEngine<T> engine, EffectCall<T> call)
        where T : CombatCreature, IKrynnEffectSubject
    {
        if (FightTarget(engine, call) is { } target && (target.TypeFlags & 0x08) != 0)
        {
            engine.State.CurrentDamage =
                unchecked((byte)(engine.State.CurrentDamage + call.Creature.ClassLevel(CharacterClass.Ranger)));
        }
    }

    // EffTypeDamageBonus (CoK 2076-2082, DKK 1798-1805): 3 more damage against a target of the kind flag $20.
    private static void BonusDamageVsType<T>(KrynnEffectEngine<T> engine, EffectCall<T> call)
        where T : CombatCreature, IKrynnEffectSubject
    {
        if (FightTarget(engine, call) is { } target && (target.TypeFlags & 0x20) != 0)
        {
            engine.State.CurrentDamage = unchecked((byte)(engine.State.CurrentDamage + 3));
        }
    }

    // EffDragonlance (CoK 2067-2074), EffDamageEqualsHitPoints (DKK 1788-1796): against a target with flag $01, the damage is the hit
    // points of the creature that has the effect (not the target's).
    private static void DamageEqualsHitPoints<T>(KrynnEffectEngine<T> engine, EffectCall<T> call)
        where T : CombatCreature, IKrynnEffectSubject
    {
        if (FightTarget(engine, call) is { } target && (target.ImmunityFlags & 0x01) != 0)
        {
            engine.State.CurrentDamage = call.Creature.HitPoints;
        }
    }

    // EffSlowPoisonHit (CoK 879-888, DKK 811-820): each tick puts the effect back for 10 minutes (the lock is set while a slow poison
    // ends) and costs the creature 1 hit point, unless it has only 1 left; the damage is of no element and is not saved against.
    // Unimplemented: the redraw of the party outside combat.
    private static void SlowPoisonHit<T>(KrynnEffectEngine<T> engine, EffectCall<T> call)
        where T : CombatCreature, IKrynnEffectSubject
    {
        if (engine.AddEffectIfNoLock(call.Creature, (byte)EffectKind.SlowPoisonHit, call.Node?.Strength ?? 0, 10) &&
            call.Creature.HitPoints > 1)
        {
            engine.State.ElementMask = 0;
            engine.InflictNonWeaponDamage(call.Creature, 1, 0, false);
        }
    }

    // EffSlowPoisonEnd (CoK 924-935, DKK 864-872): the slow poison hit effect goes, with the lock set so that its removal does not add
    // it again.
    // DECIDED (user, 2026-12-25, EH-11): DKK's rule in both games: a creature still poisoned collapses and stays poisoned. CoK's source
    // kills it ("dies from poison") and takes the poison away.
    private static void SlowPoisonEnd<T>(KrynnEffectEngine<T> engine, EffectCall<T> call)
        where T : CombatCreature, IKrynnEffectSubject
    {
        if (EffectEngine<T>.Find(call.Creature, Poisoned) is not null)
        {
            engine.KillCreature(call.Creature, CreatureStatus.Unconscious, engine.Texts.PoisonCollapse);
        }

        engine.State.EffectLock = 1;
        engine.RemoveEffect(call.Creature, (byte)EffectKind.SlowPoisonHit);
        engine.State.EffectLock = 0;
    }

    // EffImmolate (CoK 1278-1294, DKK 1387-1402): at the start of its turn the creature burns everything next to it, friend or foe, for
    // 1d6, with no save.
    // DECIDED (user, 2026-12-25, EH-12): both games deal fire damage and show the small burst with its sound, as DKK does, and CoK keeps
    // its "immolates" line. CoK's source sets no element (the last one stays) and shows no burst; DKK's prints nothing.
    private static void Immolate<T>(KrynnEffectEngine<T> engine, EffectCall<T> call)
        where T : CombatCreature, IKrynnEffectSubject
    {
        var creature = call.Creature;
        engine.State.TargetX = creature.X;
        engine.State.TargetY = creature.Y;
        if (engine.Texts.Immolates is { } text)
        {
            engine.Messages.CreatureMessage(creature, text, true);
        }

        engine.Host.ShowImmolation(creature);
        foreach (var target in engine.Host.BuildTargetList(creature, 1).Skip(1).ToList())
        {
            engine.State.ElementMask = 0x01;
            engine.InflictNonWeaponDamage(target, engine.RollDamageDice(1, 6), 0, false);
        }
    }

    // EffConRegeneration (CoK 1395-1400, DKK 1192-1197): each tick puts the effect back for 60 minutes and heals 1 hit point, which
    // AnnounceHealStatus (charhlp.pas, CoK 1341-1353, DKK 1353-1363) tells.
    // Unimplemented: the redraw of the party outside combat.
    private static void ConstitutionRegeneration<T>(KrynnEffectEngine<T> engine, EffectCall<T> call)
        where T : CombatCreature, IKrynnEffectSubject
    {
        var creature = call.Creature;
        if (engine.AddEffectIfNoLock(creature, (byte)EffectKind.ConstitutionRegeneration, call.Node?.Strength ?? 0, 60) &&
            engine.RestoreHitPoints(creature, 1, true))
        {
            var text = creature.HitPoints == creature.MaximumHitPoints ? engine.Texts.FullyHealed : engine.Texts.PartiallyHealed;
            engine.Messages.CreatureMessage(creature, text, true);
        }
    }

    private static T? FightTarget<T>(KrynnEffectEngine<T> engine, EffectCall<T> call)
        where T : CombatCreature, IKrynnEffectSubject =>
        engine.InCombat ? KrynnEffectEngine<T>.TargetOf(call.Creature) : null;
}
