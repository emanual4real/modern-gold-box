using ChampionsOfKrynn.Core.Items;
using ModernGoldBox.Core.Combat;
using ModernGoldBox.Core.Magic;

namespace ChampionsOfKrynn.Core.Combat.Effects;

/// <summary>CoK's own handlers that act on the attack roll, the armor class, the save and the damage of a hit (effhndlr.pas).</summary>
internal static class ChampionsRollEffects
{
    private const byte Fire = 0x01;
    private const byte Magical = 0x08;

    public static void Register(ChampionsEffectEngine engine)
    {
        engine.Register(EffectKind.Curse, Curse);
        engine.Register(EffectKind.ProtectionFromGood, ProtectionFromGood);
        engine.Register(EffectKind.ProtectionFromGoodRadius, ProtectionFromGood);

        // EffCombatBonus (1331-1336): 2 on the attack roll and 2 better armor class.
        engine.Register(EffectKind.CombatBonus, (e, call) =>
        {
            e.CurrentAttackRoll += 2;
            ChampionsEffectEngine.ChangeArmorClass(call.Creature, -2, -2);
        });

        // EffAttackPenaltyOne (2104-2107).
        engine.Register(EffectKind.MinusOneAttack, (e, _) => e.CurrentAttackRoll--);

        // EffCancelDamage (1350-1354).
        engine.Register(EffectKind.CancelDamage, (e, _) => e.NullifyAttack(0));
        engine.Register(EffectKind.RingOfFireResistance, RingOfFireResistance);
        engine.Register(EffectKind.DragonSlayerWeapon, DragonSlayer);
        engine.Register(EffectKind.HalfSlashingPiercing, HalfSlashingPiercing);
        engine.Register(EffectKind.HolyWaterVulnerability, HolyWater);
    }

    // EffCurse (758-765): 5 less morale, not below 0, and 1 less on the attack roll.
    private static void Curse(ChampionsEffectEngine engine, EffectCall<CombatantState> call)
    {
        engine.State.MoraleValue = (byte)Math.Max(0, engine.State.MoraleValue - 5);
        engine.CurrentAttackRoll--;
    }

    // EffProtGood (818-825): as Protection from Evil, against the good alignments (0, 3 and 6).
    private static void ProtectionFromGood(ChampionsEffectEngine engine, EffectCall<CombatantState> call)
    {
        if (engine.State.CurrentCreature?.Character.Identity.Alignment is 0 or 3 or 6)
        {
            engine.ChangeSaveRoll(2);
            engine.CurrentAttackRoll -= 2;
        }
    }

    // EffRingFireRes (1382-1393): against fire, 2 less damage for each die, but at least 1 a die, and 4 on the save; fire that is not
    // magical does nothing.
    private static void RingOfFireResistance(ChampionsEffectEngine engine, EffectCall<CombatantState> call)
    {
        var state = engine.State;
        if ((state.ElementMask & Fire) == 0)
        {
            return;
        }

        for (var die = 0; die < state.CurrentDiceCount; die++)
        {
            state.CurrentDamage = Math.Max(unchecked((byte)(state.CurrentDamage - 2)), state.CurrentDiceCount);
        }

        engine.ChangeSaveRoll(4);
        if ((state.ElementMask & Magical) == 0)
        {
            engine.NullifyAttack(0);
        }
    }

    // EffDragonSlayer (1637-1644): against a target with flag $01, 3 times a d12 plus 4 plus the strength adjustment, and 2 on the
    // attack roll.
    // SOURCE DEFECT (C# requirement): the target is read without a nil check (1639-1640); with none, nothing happens.
    private static void DragonSlayer(ChampionsEffectEngine engine, EffectCall<CombatantState> call)
    {
        if (ChampionsEffectEngine.TargetOf(call.Creature) is { } target && (target.Character.Runtime.TargetFlags & 0x01) != 0)
        {
            engine.State.CurrentDamage = unchecked((byte)((engine.Roll(1, 12) * 3) + 4 +
                Characters.CharacterCombatAdjustments.StrengthDamage(call.Creature.Character)));
            engine.CurrentAttackRoll += 2;
        }
    }

    // EffHalfSlashPierce (1953-1961): half damage from a weapon whose item type has no flags, or bit $01.
    private static void HalfSlashingPiercing(ChampionsEffectEngine engine, EffectCall<CombatantState> call)
    {
        if (engine.State.CurrentCreature is { } attacker &&
            engine.Host.FindDamagingWeapon(attacker) is { } weapon &&
            (weapon.WeaponClass == 0 || (weapon.WeaponClass & 0x01) != 0))
        {
            engine.State.CurrentDamage /= 2;
        }
    }

    // EffHolyWater (1963-1969): a vial of holy water does 1d6+1.
    private static void HolyWater(ChampionsEffectEngine engine, EffectCall<CombatantState> call)
    {
        if (engine.State.CurrentCreature is { } attacker &&
            engine.Session.ReadiedWeapon(attacker) is { } weapon &&
            weapon.Type == KnownItemTypes.HolyWaterVial)
        {
            engine.State.CurrentDamage = (byte)(engine.RollDamageDice(1, 6) + 1);
        }
    }
}
