using ModernGoldBox.Core.Combat;
using ModernGoldBox.Core.Magic;

namespace ModernGoldBox.Core.Combat.Effects;

/// <summary>
/// The shared handlers that cancel or change the damage or the effect being added (effhndlr.pas of both games), by the element of the
/// attack: $01 fire, $02 cold, $04 electricity, $08 magical, $20 breath.
/// </summary>
internal static class ResistanceEffects
{
    private const byte Charm = (byte)EffectKind.Charm;
    private const byte Held = (byte)EffectKind.Held;
    private const byte Sleep = (byte)EffectKind.Sleep;
    private const byte Fire = 0x01;
    private const byte Cold = 0x02;
    private const byte Breath = 0x20;

    public static void Register<T>(GoldBoxEffectEngine<T> engine)
        where T : CombatCreature, IGoldBoxEffectSubject
    {
        engine.Register((byte)EffectKind.ResistCold, ResistCold);
        engine.Register((byte)EffectKind.ResistFire, ResistFire);
        engine.Register((byte)EffectKind.FireShieldHot, FireShieldHot);
        engine.Register((byte)EffectKind.FireShieldCold, FireShieldCold);
        engine.Register((byte)EffectKind.HalfElfResistance, (e, _) => ResistCharmAndSleep(e, 30));
        engine.Register((byte)EffectKind.ElfResistance, (e, _) => ResistCharmAndSleep(e, 90));
        engine.Register((byte)EffectKind.ImmuneCharmSleep, (e, _) => CancelCharmAndSleep(e));
        engine.Register((byte)EffectKind.ImmuneHold, (e, _) => e.NullifyAttack(Held));
        engine.Register((byte)EffectKind.ImmunePoisonHold, ImmunePoisonAndHold);
        engine.Register((byte)EffectKind.ImmuneCold, ImmuneCold);
        engine.Register((byte)EffectKind.ImmuneDragonBreath, ImmuneBreath);
        engine.Register((byte)EffectKind.ProtectionFromMissiles, ProtectionFromMissiles);
        engine.Register((byte)EffectKind.HalfDamageFromWeaponClass, HalfDamageFromWeaponClass);
        engine.Register((byte)EffectKind.NeedsMagicWeapon, NeedsMagicWeapon);
    }

    // EffResistCold (CoK 827-833, DKK 774-780): against cold half the damage and 3 on the save.
    private static void ResistCold<T>(GoldBoxEffectEngine<T> engine, EffectCall<T> call)
        where T : CombatCreature, IGoldBoxEffectSubject
    {
        if ((engine.State.ElementMask & Cold) != 0)
        {
            engine.State.CurrentDamage /= 2;
            engine.ChangeSaveRoll(3);
        }
    }

    // EffResistFire (CoK 908-914, DKK 838-844): against fire, not on removal, the same.
    private static void ResistFire<T>(GoldBoxEffectEngine<T> engine, EffectCall<T> call)
        where T : CombatCreature, IGoldBoxEffectSubject
    {
        if (!call.Removed && (engine.State.ElementMask & Fire) != 0)
        {
            engine.State.CurrentDamage /= 2;
            engine.ChangeSaveRoll(3);
        }
    }

    // EffFireVulnerable (CoK 1308-1314), EffFireShieldHot (DKK 1145-1150): 2 on a save against cold; fire damage doubles when the
    // last save was failed.
    private static void FireShieldHot<T>(GoldBoxEffectEngine<T> engine, EffectCall<T> call)
        where T : CombatCreature, IGoldBoxEffectSubject
    {
        if ((engine.State.ElementMask & Cold) != 0)
        {
            engine.ChangeSaveRoll(2);
        }
        else if ((engine.State.ElementMask & Fire) != 0 && !engine.State.CurrentSaveResult)
        {
            engine.State.CurrentDamage = unchecked((byte)(engine.State.CurrentDamage * 2));
        }
    }

    // EffColdVulnerable (CoK 1316-1322), EffFireShieldCold (DKK 1152-1157): 2 on a save against fire; cold damage doubles.
    // SOURCE DEFECT: CoK effhndlr.pas:1320 and DKK effhndlr.pas:1155 test GDVars.recentlySaved, the game-saved flag, where the hot
    // shield tests the save result.
    private static void FireShieldCold<T>(GoldBoxEffectEngine<T> engine, EffectCall<T> call)
        where T : CombatCreature, IGoldBoxEffectSubject
    {
        if ((engine.State.ElementMask & Fire) != 0)
        {
            engine.ChangeSaveRoll(2);
        }
        else if ((engine.State.ElementMask & Cold) != 0 && !engine.State.RecentlySaved)
        {
            engine.State.CurrentDamage = unchecked((byte)(engine.State.CurrentDamage * 2));
        }
    }

    // EffHalfElfResistance (CoK 900-906, DKK 830-836) 30%, EffElfResistance (CoK 1922-1928, DKK 1620-1626) 90%.
    private static void ResistCharmAndSleep<T>(GoldBoxEffectEngine<T> engine, int chance)
        where T : CombatCreature, IGoldBoxEffectSubject
    {
        if (engine.Roll(1, 100) <= chance)
        {
            CancelCharmAndSleep(engine);
        }
    }

    // EffImmuneSleepCharm (CoK 1930-1934, DKK 1628-1632).
    private static void CancelCharmAndSleep<T>(GoldBoxEffectEngine<T> engine)
        where T : CombatCreature, IGoldBoxEffectSubject
    {
        engine.NullifyAttack(Charm);
        engine.NullifyAttack(Sleep);
    }

    // EffImmuneParalysisPoison (CoK 1946-1951, DKK 1644-1649): poison and hold are nullified, and a save against poison (type 0) is a
    // sure one.
    private static void ImmunePoisonAndHold<T>(GoldBoxEffectEngine<T> engine, EffectCall<T> call)
        where T : CombatCreature, IGoldBoxEffectSubject
    {
        engine.NullifyAttack((byte)EffectKind.Poisoned);
        engine.NullifyAttack(Held);
        if (engine.State.CurrentSaveType == 0)
        {
            engine.State.CurrentSaveRoll = 100;
        }
    }

    // EffImmuneCold (CoK 1941-1944, DKK 1639-1642).
    private static void ImmuneCold<T>(GoldBoxEffectEngine<T> engine, EffectCall<T> call)
        where T : CombatCreature, IGoldBoxEffectSubject
    {
        if ((engine.State.ElementMask & Cold) != 0)
        {
            engine.NullifyAttack(0);
        }
    }

    // EffImmuneBreath (CoK 1624-1630, DKK 1448-1454): a breath attack does nothing.
    private static void ImmuneBreath<T>(GoldBoxEffectEngine<T> engine, EffectCall<T> call)
        where T : CombatCreature, IGoldBoxEffectSubject
    {
        if ((engine.State.ElementMask & Breath) != 0)
        {
            engine.NullifyAttack(0);
            engine.Messages.CreatureMessage(call.Creature, engine.Texts.Unaffected, true);
        }
    }

    // EffHalfPierceBash (CoK 1899-1905), EffHalfDamageFromWeaponClass (DKK 1597-1603): half damage from some kinds of weapon.
    private static void HalfDamageFromWeaponClass<T>(GoldBoxEffectEngine<T> engine, EffectCall<T> call)
        where T : CombatCreature, IGoldBoxEffectSubject
    {
        if (CurrentWeapon(engine) is { } weapon && engine.IsHalvedByWeaponClass(weapon))
        {
            engine.State.CurrentDamage /= 2;
        }
    }

    // EffNeedMagicWeapon (CoK 1973-1980), EffWeaponResistance (DKK 1667-1675): damage from a weapon with no plus is nothing, unless the
    // attacker (the current character) is a monster of level 4 or more.
    private static void NeedsMagicWeapon<T>(GoldBoxEffectEngine<T> engine, EffectCall<T> call)
        where T : CombatCreature, IGoldBoxEffectSubject
    {
        if (engine.State.CurrentCreature is { } attacker &&
            CurrentWeapon(engine) is null or { Plus: 0 } &&
            (!attacker.IsMonster || attacker.HighestLevel < 4))
        {
            engine.State.CurrentDamage = 0;
        }
    }

    // EffProtNormalMissiles (CoK 1234-1238, DKK 1101-1106) with AvoidMissile (CoK 1206-1216, DKK 1071-1082): in combat, an attack from
    // beyond an adjacent cell with a weapon of no plus misses. The d100 against 100 is still rolled.
    // SOURCE DEFECT: CoK effhndlr.pas:1215 takes the hit back from the first form even for a second-form hit.
    // Unimplemented: Dec(GDVars.hitsMade[1]); nothing in either source reads it after RollAttacks resets it.
    private static void ProtectionFromMissiles<T>(GoldBoxEffectEngine<T> engine, EffectCall<T> call)
        where T : CombatCreature, IGoldBoxEffectSubject
    {
        if (engine.InCombat &&
            CurrentWeapon(engine) is { Plus: 0 } &&
            engine.Host.Distance(engine.State.CurrentCreature!, call.Creature) > 1 &&
            engine.Roll(1, 100) <= 100)
        {
            engine.Messages.CreatureMessage(call.Creature, engine.Texts.AvoidsIt, true);
            engine.State.CurrentDamage = 0;
            engine.CurrentAttackRoll = -1;
        }
    }

    private static DamagingWeaponInfo? CurrentWeapon<T>(GoldBoxEffectEngine<T> engine)
        where T : CombatCreature, IGoldBoxEffectSubject =>
        engine.State.CurrentCreature is { } attacker ? engine.Host.FindDamagingWeapon(attacker) : null;
}
