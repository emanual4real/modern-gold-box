using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;

namespace DeathKnightsOfKrynn.Core.Combat;

/// <summary>
/// The handlers only DKK has that change the damage of a weapon hit or act on the creature hit (effhndlr.pas, DKK).
/// </summary>
// Frost giant strength (113) is an empty procedure in the source (effhndlr.pas:1784-1786), so it has no handler here.
// SOURCE DEFECT (C# requirement): where a handler reads combat^.target and the creature has none, the source dereferences nil
// (undefined behavior); C# does nothing instead (effhndlr.pas:705-707).
internal static class DamageEffectHandlers
{
    private const byte StunOnHit = 2;
    private const byte Entangled = 6;
    private const byte NeedsPlusThreeWeapon = 66;
    private const byte FireTouch = 74;

    public static void Register(EffectEngine engine)
    {
        engine.Register(StunOnHit, StunOnHitHandler);
        engine.Register(NeedsPlusThreeWeapon, RequirePlusThreeWeapon);
        engine.Register(FireTouch, FireTouchHandler);
    }

    // EffStunOnHit (701-709): in combat, a hit entangles the target for 3 minutes unless it makes a type 1 save. Not on removal.
    private static void StunOnHitHandler(EffectEngine engine, EffectCall call)
    {
        if (engine.Combat.InCombat && !call.Removed && call.Creature.Target is { } target &&
            !engine.Services.RollSavingThrow(target, 1, 0))
        {
            engine.AddEffectWithMessage(target, Entangled, 3, 0, false, false, false, CombatMessageText.Stunned);
        }
    }

    // EffFireTouch (1456-1466): in combat, a hit burns the target for 2d6 of no element; a made type 4 save takes half.
    private static void FireTouchHandler(EffectEngine engine, EffectCall call)
    {
        if (engine.Combat.InCombat && call.Creature.Target is { } target)
        {
            engine.State.ElementMask = 0;
            var damage = engine.RollDamageDice(2, 6);
            engine.InflictNonWeaponDamage(target, damage, 2, engine.Services.RollSavingThrow(target, 4, 0));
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
