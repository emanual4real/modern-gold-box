using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;

namespace DeathKnightsOfKrynn.Core.Combat;

/// <summary>The remaining small handlers only DKK has (effhndlr.pas, DKK).</summary>
// Empty procedures in the source, so they have no handler here (an effect with no handler does nothing when it fires): EffNone
// (1824-1826, registered for 20 ids), EffNoneB (1064), EffNoneC (1162), EffMagicalBoots (766-772), EffLayOnHandsUsed (1744-1746), EffPoisoned (1159-1160) and
// EffWantsToKill (1588-1590).
// EffGrantItemEffect (1828-1837) is the engine's item handler (EffectEngine.CallItemHandler), not a registered effect handler.
// The messages are printed through engine.Messages (effhndlr.pas:1518, 1526, 1654, 1662).
internal static class MiscEffectHandlers
{
    private const byte Highlighted = 13;
    private const byte Slowed = 42;
    private const byte RegenerateThree = 84;
    private const byte ShockHealsFireSlows = 101;
    private const byte PaladinCureReset = 110;
    private const int PaladinClass = 3;

    public static void Register(EffectEngine engine)
    {
        engine.Register(RegenerateThree, RegenerateThreeHandler);
        engine.Register(Highlighted, (engine, call) => EffectEngine.ChangeArmorClass(call.Creature, 2, 2));
        engine.Register(ShockHealsFireSlows, ShockHealsFireSlowsHandler);
        engine.Register(PaladinCureReset, PaladinCureResetHandler);
    }

    // EffMagicallyHighlighted (805-809): armor class 2 worse, front and rear.

    // EffPaladinCureReset (1748-1754): when it ends, the paladin's cures come back: one, and one more for each 5 levels.
    private static void PaladinCureResetHandler(EffectEngine engine, EffectCall call)
    {
        if (call.Removed)
        {
            var level = call.Creature.Character.Progression.ClassLevels[PaladinClass];
            call.Creature.Character.Identity.CureAbility = unchecked((byte)((level / 5) + 1));
        }
    }

    // EffShockHealsFireSlows (1651-1665): magical electricity heals the creature, by GDVars.currentDiceCount; magical fire or cold
    // slows it for 2d6 minutes; every attack then does nothing.
    // SOURCE DEFECT: the healing is the dice count of the last damage roll (fxengine.pas:679), not the damage (the iron golem's
    // handler, effhndlr.pas:1561, uses the damage); the port keeps that. The hit point sum is a Byte and wraps before the cap.
    private static void ShockHealsFireSlowsHandler(EffectEngine engine, EffectCall call)
    {
        var mask = engine.State.ElementMask;
        if ((mask & 0x04) != 0 && (mask & 0x08) != 0)
        {
            var hitPoints = call.Creature.Character.HitPoints;
            engine.Messages.CreatureMessage(call.Creature, CombatMessageText.Healed, true);
            var healed = unchecked((byte)(hitPoints.Current + engine.State.CurrentDiceCount));
            call.Creature.Character.HitPoints = hitPoints.With(_w => { _w.Current = healed > hitPoints.Maximum ? hitPoints.Maximum : healed; });
        }
        else if ((mask & 0x03) != 0 && (mask & 0x08) != 0)
        {
            EffectEngine.AddEffect(call.Creature, Slowed, engine.Roll(2, 6), 255, false);
            engine.Messages.CreatureMessage(call.Creature, CombatMessageText.IsSlowed, true);
        }

        engine.NullifyAttack(0);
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
