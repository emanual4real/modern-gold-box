using DeathKnightsOfKrynn.Core.Characters;

namespace DeathKnightsOfKrynn.Core.Combat;

/// <summary>
/// The handlers that add to, or set, the damage of a weapon hit or that act on the creature hit (effhndlr.pas, DKK): they run on
/// the weapon damage conditions (4 for the attacker's effects, 5 for the defender's) and the hit conditions (2 and 3).
/// </summary>
// Unimplemented: Fire touch (74) and Shock attacker (112), which need FxEngine.InflictNonWeaponDamage and RollDamageDice (fxengine.pas:84,
// 139), not ported; the "paralyzed" and "stunned" texts (PrintNameStringAnim). Frost giant strength (113) is an empty procedure in the
// source (effhndlr.pas:1784-1786), so it has no handler here.
// SOURCE DEFECT (C# requirement): where a handler reads combat^.target and the creature has none, the source dereferences nil
// (undefined behavior); C# does nothing instead (effhndlr.pas:1680-1682, 1792-1794, 1802-1803, 705-707, 635-636).
internal static class DamageEffectHandlers
{
    private const byte StunOnHit = 2;
    private const byte Entangled = 6;
    private const byte NeedsPlusThreeWeapon = 66;
    private const byte ParalyzingTouch = 69;
    private const byte Held = 52;
    private const byte RangerBonusDamage = 105;
    private const byte DamageEqualsHitPoints = 114;
    private const byte BonusDamageVsType = 115;
    private const int RangerClass = 4;

    public static void Register(EffectEngine engine)
    {
        engine.Register(StunOnHit, StunOnHitHandler);
        engine.Register(NeedsPlusThreeWeapon, RequirePlusThreeWeapon);
        engine.Register(ParalyzingTouch, (engine, call) => ParalyzeTarget(engine, call.Creature, 100));
        engine.Register(RangerBonusDamage, RangerDamageBonus);
        engine.Register(DamageEqualsHitPoints, DamageEqualsHitPointsHandler);
        engine.Register(BonusDamageVsType, TypeDamageBonus);
    }

    // EffStunOnHit (701-709): in combat, a hit entangles the target for 3 minutes unless it makes a type 1 save. Not on removal.
    private static void StunOnHitHandler(EffectEngine engine, EffectCall call)
    {
        if (engine.Combat.InCombat && !call.Removed && call.Creature.Target is { } target &&
            !engine.Services.RollSavingThrow(target, 1, 0))
        {
            engine.AddEffectWithMessage(target, Entangled, 3, 0, false, false, false);
        }
    }

    // ParalyzeTarget (633-642), by EffParalyzingHit (1382-1385): in combat, the target is held for the minutes unless it saves.
    internal static void ParalyzeTarget(EffectEngine engine, RoundCreature creature, ushort minutes)
    {
        if (engine.Combat.InCombat && creature.Target is { } target && !engine.Services.RollSavingThrow(target, 0, 0))
        {
            EffectEngine.AddEffect(target, Held, minutes, 12, false);
        }
    }

    // EffRangerDamageBonus (1677-1684): against a target of the kind flag $08, the ranger levels are added to the damage.
    private static void RangerDamageBonus(EffectEngine engine, EffectCall call)
    {
        if (engine.Combat.InCombat && call.Creature.Target is { } target && (target.Character.Identity.TypeFlags & 0x08) != 0)
        {
            engine.State.CurrentDamage = unchecked((byte)(engine.State.CurrentDamage +
                call.Creature.Character.Progression.ClassLevels[RangerClass]));
        }
    }

    // EffTypeDamageBonus (1798-1805): 3 more damage against a target of the kind flag $20.
    private static void TypeDamageBonus(EffectEngine engine, EffectCall call)
    {
        if (engine.Combat.InCombat && call.Creature.Target is { } target && (target.Character.Identity.TypeFlags & 0x20) != 0)
        {
            engine.State.CurrentDamage = unchecked((byte)(engine.State.CurrentDamage + 3));
        }
    }

    // EffDamageEqualsHitPoints (1788-1796): against a target with immunity flag $01, the damage is the hit points of the creature
    // that has the effect (the source reads character^.hitPoints, not the target's).
    private static void DamageEqualsHitPointsHandler(EffectEngine engine, EffectCall call)
    {
        if (engine.Combat.InCombat && call.Creature.Target is { } target && (target.Character.Identity.ImmunityFlags & 0x01) != 0)
        {
            engine.State.CurrentDamage = call.Creature.Character.HitPoints.Current;
        }
    }

    // EffRequirePlusThreeWeapon (1237-1245): damage from a weapon below plus 3 (or none) is nothing, unless the attacker is a
    // monster of level 4 or more.
    private static void RequirePlusThreeWeapon(EffectEngine engine, EffectCall call)
    {
        if (engine.State.CurrentCreature is not { } attacker)
        {
            return;
        }

        var weapon = engine.Services.FindDamagingWeapon(attacker);
        if ((weapon is null || weapon.Value.Plus < 3) &&
            (attacker.Character.Identity.Race < Race.Monster || attacker.Character.Progression.HighestLevel < 4))
        {
            engine.State.CurrentDamage = 0;
        }
    }
}
