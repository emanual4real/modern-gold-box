using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Magic;

namespace DeathKnightsOfKrynn.Core.Combat;

/// <summary>The handlers of spell and item effects that protect, dispel or disrupt, where DKK differs or stands alone (effhndlr.pas, DKK).</summary>
internal static class SpellEffectHandlers
{
    private const byte MajorGlobe = 59;
    private const byte DispellingEvil = 4;
    private const byte Charm = 11;
    private const byte DispelEvil = 34;
    private const byte Confused = 35;
    private const byte Slowed = 42;
    private const byte Held = 52;
    private const byte MindBlank = 58;
    private const byte IronSkin = 60;
    private const byte Feebleminded = 61;
    private const byte FireHealsShockSlows = 87;
    private const byte Fear = 111;
    private const byte Disruption = 117;

    public static void Register(EffectEngine engine)
    {
        engine.Register(DispellingEvil, DispelEvilHandler);
        engine.Register(DispelEvil, DispelEvilTouch);
        engine.Register(MindBlank, MindBlankHandler);
        engine.Register(IronSkin, IronSkinHandler);
        engine.Register(FireHealsShockSlows, IronGolem);
        engine.Register(Disruption, DisruptionHandler);
        engine.Register(MajorGlobe, (e, _) => e.CancelSpellBelow(5));
    }

    // EffDispelEvil (726-730), for the effect Dispelling evil: 7 off the attack roll against an attacker of the evil kind ($01).
    // The current character is the attacker, not the creature with the effect.
    private static void DispelEvilHandler(EffectEngine engine, EffectCall call)
    {
        if (!call.Removed && engine.State.CurrentCreature is { } attacker && (attacker.Character.Identity.TypeFlags & 0x01) != 0)
        {
            engine.Combat.CurrentAttackRoll -= 7;
        }
    }

    // EffDispelEvilTouch (984-998): in combat, a touch on a target of the evil kind that fails a type 4 save sends it away (status
    // Gone) and spends both dispel effects.
    // SOURCE DEFECT (C# requirement): the source dereferences a nil target (987-989); C# does nothing for a creature with none.
    private static void DispelEvilTouch(EffectEngine engine, EffectCall call)
    {
        if (call.Removed || !engine.Combat.InCombat || call.Creature.Target is not { } target)
        {
            return;
        }

        if ((target.Character.Identity.TypeFlags & 0x01) != 0 && !engine.Services.RollSavingThrow(target, 4, 0))
        {
            engine.KillCreature(target, CreatureStatus.Gone, CombatMessageText.Dispelled);
            engine.RemoveEffect(call.Creature, DispellingEvil);
            engine.RemoveEffect(call.Creature, DispelEvil);
        }
        else
        {
            engine.Messages.CreatureMessage(target, CombatMessageText.ResistsDispelEvil, true);
            engine.Messages.Pause();
        }
    }

    // EffMindBlank (1171-1178): charm, confusion, hold, feeblemind and fear are refused.
    // SOURCE DEFECT: no condition lists effect 58 (fxengine.pas:331-514), so the handler registered for it (effhndlr.pas:1898) is
    // never called in play; the port keeps that and the condition table does not list it either.
    private static void MindBlankHandler(EffectEngine engine, EffectCall call)
    {
        foreach (var effect in new[] { Charm, Confused, Held, Feebleminded, Fear })
        {
            engine.NullifyAttack(effect);
        }
    }

    // EffIronSkin (1186-1190): armor class 4 better, front and rear.
    private static void IronSkinHandler(EffectEngine engine, EffectCall call) =>
        EffectEngine.ChangeArmorClass(call.Creature, -4, -4);

    // EffIronGolem (1557-1570): magical fire heals the creature by the damage; electricity slows it for 3 minutes; every attack,
    // whatever its element, then does no damage. The hit point sum is a Byte in the source and wraps before the cap.
    private static void IronGolem(EffectEngine engine, EffectCall call)
    {
        var mask = engine.State.ElementMask;
        if ((mask & 0x01) != 0 && (mask & 0x08) != 0)
        {
            var hitPoints = call.Creature.Character.HitPoints;
            engine.Messages.CreatureMessage(call.Creature, CombatMessageText.Healed, true);
            var healed = unchecked((byte)(hitPoints.Current + engine.State.CurrentDamage));
            call.Creature.Character.HitPoints = hitPoints.With(_w => { _w.Current = healed > hitPoints.Maximum ? hitPoints.Maximum : healed; });
        }
        else if ((mask & 0x04) != 0)
        {
            EffectEngine.AddEffect(call.Creature, Slowed, 3, 255, false);
            engine.Messages.CreatureMessage(call.Creature, CombatMessageText.IsSlowed, true);
        }

        engine.NullifyAttack(0);
    }

    // DECIDED (user, 2026-12-25, EH-4): each game keeps its own rule, so this handler is DKK's alone.
    // EffDisruption (1807-1817): in combat, double damage against a target of kind $02, else a target that is undead (any undead
    // level) is sent away.
    // SOURCE DEFECT (C# requirement): the source dereferences a nil target (1811-1812); C# does nothing for a creature with none.
    private static void DisruptionHandler(EffectEngine engine, EffectCall call)
    {
        if (!engine.Combat.InCombat || call.Removed || call.Creature.Target is not { } target)
        {
            return;
        }

        if ((target.Character.Identity.TypeFlags & 0x02) != 0)
        {
            engine.State.CurrentDamage = unchecked((byte)(engine.State.CurrentDamage * 2));
        }
        else if (target.Character.Combat.LevelUndead != 0)
        {
            engine.KillCreature(target, CreatureStatus.Gone, CombatMessageText.Disrupted);
        }
    }
}
