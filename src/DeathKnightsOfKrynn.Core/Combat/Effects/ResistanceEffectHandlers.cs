using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;

namespace DeathKnightsOfKrynn.Core.Combat;

/// <summary>
/// The passive immunity, resistance and vulnerability handlers (effhndlr.pas, DKK): they cancel or change the damage
/// (<see cref="EffectState.CurrentDamage"/>) or the effect being added (<see cref="EffectState.CurrentEffectId"/>) by the
/// element of the attack (<see cref="EffectState.ElementMask"/>: $01 fire, $02 cold, $04 electricity, $08 magical, $20 breath).
/// </summary>
// The creature messages the source prints are sent through engine.Messages ("unaffected" for EffImmuneBreath 1450-1453,
// "healed" for EffHealedByFire 1477, "avoids it" for AvoidMissile 1071-1084). The spell damage conditions (6 and 20) have no
// caller yet because the spell code (magic.pas) is not ported, so the elemental handlers run today only through the effect
// engine's own tests; the weapon damage conditions (4, 5) and the effect-added condition (9) are wired.
internal static class ResistanceEffectHandlers
{
    private const byte Charm = 11;
    private const byte HalfElfResistance = 18;
    private const byte Confused = 35;
    private const byte ProtectionFromMissiles = 41;
    private const byte Held = 52;
    private const byte Sleep = 53;
    private const byte ImmuneElectricity = 65;
    private const byte ImmuneDragonBreath = 73;
    private const byte ColdVulnerable = 75;
    private const byte HealedByFire = 76;
    private const byte ImmuneConfusion = 80;
    private const byte ResistColdElectricity = 83;
    private const byte ImmuneFear = 92;
    private const byte HalfDamageFromWeaponClass = 93;
    private const byte ElfResistance = 95;
    private const byte ImmuneCharmSleep = 96;
    private const byte ImmuneHold = 97;
    private const byte ImmuneCold = 98;
    private const byte NeedsMagicWeapon = 103;
    private const byte Fear = 111;

    private const byte Fire = 0x01;
    private const byte Cold = 0x02;
    private const byte Electricity = 0x04;
    private const byte Magical = 0x08;
    private const byte Breath = 0x20;

    public static void Register(EffectEngine engine)
    {
        engine.Register(HalfElfResistance, HalfElfResistanceHandler);
        engine.Register(ProtectionFromMissiles, ProtNormalMissiles);
        engine.Register(ImmuneElectricity, ImmuneElectricityHandler);
        engine.Register(ImmuneDragonBreath, ImmuneBreathHandler);
        engine.Register(ColdVulnerable, ColdVulnerableHandler);
        engine.Register(HealedByFire, HealedByFireHandler);
        engine.Register(ImmuneConfusion, (engine, _) => engine.NullifyAttack(Confused));
        engine.Register(ResistColdElectricity, ResistColdAndElectricityHandler);
        engine.Register(ImmuneFear, (engine, _) => engine.NullifyAttack(Fear));
        engine.Register(HalfDamageFromWeaponClass, HalfDamageFromWeaponClassHandler);
        engine.Register(ElfResistance, ElfResistanceHandler);
        engine.Register(ImmuneCharmSleep, ImmuneSleepCharmHandler);
        engine.Register(ImmuneHold, (engine, _) => engine.NullifyAttack(Held));
        engine.Register(ImmuneCold, ImmuneColdHandler);
        engine.Register(NeedsMagicWeapon, WeaponResistance);
    }

    // EffImmuneElectricity (1232-1235).
    private static void ImmuneElectricityHandler(EffectEngine engine, EffectCall call)
    {
        if ((engine.State.ElementMask & Electricity) != 0)
        {
            engine.State.CurrentDamage = 0;
        }
    }

    // EffImmuneBreath (1448-1454): a breath attack does nothing.
    private static void ImmuneBreathHandler(EffectEngine engine, EffectCall call)
    {
        if ((engine.State.ElementMask & Breath) != 0)
        {
            engine.NullifyAttack(0);
            engine.Messages.CreatureMessage(call.Creature, CombatMessageText.Unaffected, true);
        }
    }

    // EffImmuneCold (1639-1642).
    private static void ImmuneColdHandler(EffectEngine engine, EffectCall call)
    {
        if ((engine.State.ElementMask & Cold) != 0)
        {
            engine.NullifyAttack(0);
        }
    }

    // EffImmuneSleepCharm (1628-1632).
    private static void ImmuneSleepCharmHandler(EffectEngine engine, EffectCall call)
    {
        engine.NullifyAttack(Charm);
        engine.NullifyAttack(Sleep);
    }

    // EffHalfElfResistance (830-836): a 30% chance to shrug off charm and sleep.
    private static void HalfElfResistanceHandler(EffectEngine engine, EffectCall call)
    {
        if (engine.Roll(1, 100) <= 30)
        {
            engine.NullifyAttack(Charm);
            engine.NullifyAttack(Sleep);
        }
    }

    // EffElfResistance (1620-1626): 90%. (The source nullifies sleep first, then charm; the order does not matter.)
    private static void ElfResistanceHandler(EffectEngine engine, EffectCall call)
    {
        if (engine.Roll(1, 100) <= 90)
        {
            engine.NullifyAttack(Sleep);
            engine.NullifyAttack(Charm);
        }
    }

    // EffResistColdAndElectricity (1537-1541).
    private static void ResistColdAndElectricityHandler(EffectEngine engine, EffectCall call)
    {
        if ((engine.State.ElementMask & (Electricity | Cold)) != 0)
        {
            engine.State.CurrentDamage /= 2;
        }
    }

    // EffColdVulnerable (1468-1471): cold does double damage. The damage is a Byte, so a result over 255 wraps as in the source.
    private static void ColdVulnerableHandler(EffectEngine engine, EffectCall call)
    {
        if ((engine.State.ElementMask & Cold) != 0)
        {
            engine.State.CurrentDamage = unchecked((byte)(engine.State.CurrentDamage * 2));
        }
    }

    // EffHealedByFire (1473-1484): fire does nothing, and a magical fire heals the creature by the damage, to its maximum.
    // The hit point sum is a Byte in the source (Inc on a Byte field), so it wraps before the cap is applied.
    private static void HealedByFireHandler(EffectEngine engine, EffectCall call)
    {
        if ((engine.State.ElementMask & Fire) == 0)
        {
            return;
        }

        if ((engine.State.ElementMask & Magical) != 0)
        {
            engine.Messages.CreatureMessage(call.Creature, CombatMessageText.Healed, true);
            var character = call.Creature.Character;
            var healed = unchecked((byte)(character.HitPoints.Current + engine.State.CurrentDamage));
            call.Creature.Character.HitPoints = character.HitPoints.With(_w => { _w.Current = healed > character.HitPoints.Maximum ? character.HitPoints.Maximum : healed; });
        }

        engine.NullifyAttack(0);
    }

    // EffHalfDamageFromWeaponClass (1597-1603): half damage from a slashing (0) or piercing (1) weapon, not a bashing one ($80).
    // The source tests Byte(wpnClass <= 1) <> 0, which is just wpnClass <= 1.
    private static void HalfDamageFromWeaponClassHandler(EffectEngine engine, EffectCall call)
    {
        if (CurrentWeapon(engine) is { WeaponClass: <= 1 })
        {
            engine.State.CurrentDamage /= 2;
        }
    }

    // EffWeaponResistance (1667-1675): damage from a weapon with no plus is nothing, unless the attacker is a monster of level 4
    // or more. The attacker is GDVars.currentCharacter, the target of the effect is not asked.
    private static void WeaponResistance(EffectEngine engine, EffectCall call)
    {
        if (engine.State.CurrentCreature is not { } attacker)
        {
            return;
        }

        var weapon = engine.Services.FindDamagingWeapon(attacker);
        var identity = attacker.Character.Identity;
        if ((weapon is null || weapon.Value.Plus == 0) &&
            (identity.Race < Race.Monster || attacker.Character.Progression.HighestLevel < 4))
        {
            engine.State.CurrentDamage = 0;
        }
    }

    // EffProtNormalMissiles (1101-1106): a missile with no plus is avoided outright.
    private static void ProtNormalMissiles(EffectEngine engine, EffectCall call)
    {
        if (CurrentWeapon(engine) is { Plus: 0 })
        {
            AvoidMissile(engine, call.Creature, 100);
        }
    }

    // AvoidMissile (1071-1084): in combat, an attack by a creature with a readied weapon from beyond an adjacent cell misses
    // on d100 within the threshold.
    // The "avoids it" message is printed. Unimplemented: Dec(GDVars.hitsMade[1]); the resolver does not keep hitsMade, and in the
    // source nothing reads it after RollAttacks resets it.
    private static void AvoidMissile(EffectEngine engine, RoundCreature target, byte threshold)
    {
        if (engine.Combat.InCombat &&
            engine.State.CurrentCreature is { } attacker &&
            engine.Services.FindDamagingWeapon(attacker) is not null &&
            engine.Services.Distance(attacker, target) > 1 &&
            engine.Roll(1, 100) <= threshold)
        {
            engine.Messages.CreatureMessage(target, CombatMessageText.AvoidsIt, true);
            engine.State.CurrentDamage = 0;
            engine.Combat.CurrentAttackRoll = -1;
        }
    }

    private static DamagingWeaponInfo? CurrentWeapon(EffectEngine engine) =>
        engine.State.CurrentCreature is { } attacker ? engine.Services.FindDamagingWeapon(attacker) : null;
}
