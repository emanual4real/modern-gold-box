using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;

namespace DeathKnightsOfKrynn.Core.Combat;

/// <summary>
/// The resistances and vulnerabilities only DKK's creatures have (effhndlr.pas, DKK), by the element of the attack
/// (<see cref="EffectState.ElementMask"/>: $01 fire, $02 cold, $04 electricity, $08 magical).
/// </summary>
internal static class ResistanceEffectHandlers
{
    private const byte Confused = 35;
    private const byte ImmuneElectricity = 65;
    private const byte ColdVulnerable = 75;
    private const byte HealedByFire = 76;
    private const byte ImmuneConfusion = 80;
    private const byte ResistColdElectricity = 83;
    private const byte ImmuneFear = 92;
    private const byte Fear = 111;

    private const byte Fire = 0x01;
    private const byte Cold = 0x02;
    private const byte Electricity = 0x04;
    private const byte Magical = 0x08;

    public static void Register(EffectEngine engine)
    {
        engine.Register(ImmuneElectricity, ImmuneElectricityHandler);
        engine.Register(ColdVulnerable, ColdVulnerableHandler);
        engine.Register(HealedByFire, HealedByFireHandler);
        engine.Register(ImmuneConfusion, (engine, _) => engine.NullifyAttack(Confused));
        engine.Register(ResistColdElectricity, ResistColdAndElectricityHandler);
        engine.Register(ImmuneFear, (engine, _) => engine.NullifyAttack(Fear));
    }

    // EffImmuneElectricity (1232-1235).
    private static void ImmuneElectricityHandler(EffectEngine engine, EffectCall call)
    {
        if ((engine.State.ElementMask & Electricity) != 0)
        {
            engine.State.CurrentDamage = 0;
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
}
