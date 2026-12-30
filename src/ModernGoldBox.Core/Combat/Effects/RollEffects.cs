using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Combat;
using ModernGoldBox.Core.Magic;

namespace ModernGoldBox.Core.Combat.Effects;

/// <summary>
/// The shared handlers that act on the attack roll, the armor class and the saving throw (effhndlr.pas of both games).
/// </summary>
internal static class RollEffects
{
    public static void Register<T>(GoldBoxEffectEngine<T> engine)
        where T : CombatCreature, IGoldBoxEffectSubject
    {
        engine.Register((byte)EffectKind.Bless, Bless);
        engine.Register((byte)EffectKind.Invisible, Invisible);
        engine.Register((byte)EffectKind.Blinking, Blinking);
        engine.Register((byte)EffectKind.FixedDiceAttack, SetAttackDamage);
        engine.Register((byte)EffectKind.ProtectionFromEvil, ProtectionFromEvil);
        engine.Register((byte)EffectKind.ProtectionFromEvilRadius, ProtectionFromEvil);
        engine.Register((byte)EffectKind.Shield, Shield);
        engine.Register((byte)EffectKind.DwarfThac0, DwarfHitBonus);
        engine.Register((byte)EffectKind.DwarfArmorClassVsGiants, DwarfDefenseBonus);
        engine.Register((byte)EffectKind.Blind, Blind);
        engine.Register((byte)EffectKind.Cursed, Cursed);
        engine.Register((byte)EffectKind.Prayer, Prayer);
        engine.Register((byte)EffectKind.MagicCloak, Displaced);
        engine.Register((byte)EffectKind.ConstitutionSaveBonus, ConstitutionSaveBonus);
        engine.Register((byte)EffectKind.EvilStenchPenalty, EvilStenchPenalty);
        engine.Register((byte)EffectKind.Highlighted, Highlighted);
        engine.Register((byte)EffectKind.InvisibleToAnimals, InvisibleToAnimals);
    }

    // EffMagicallyHighlighted (DKK effhndlr.pas:805-809, DQK effects.c:696-703): armor class 2 worse, front and rear.
    private static void Highlighted<T>(GoldBoxEffectEngine<T> engine, EffectCall<T> call)
        where T : CombatCreature, IGoldBoxEffectSubject =>
        GoldBoxEffectEngine<T>.ChangeArmorClass(call.Creature, 2, 2);

    // DECIDED (user, 2026-12-25): DQK's effect (effects.c:667-673, DQK) in CoK and DKK: an attacker with one of the type bits $45
    // that does not see invisible loses 4 on the attack roll.
    // DECIDED (user, 2026-12-25): DQK effects.c:671 tests the protected creature's type and See Invisible, which is what the
    // handler is given (fxcore.c:494, DQK), so the spell did nothing for the party. The port tests the attacker's.
    private static void InvisibleToAnimals<T>(GoldBoxEffectEngine<T> engine, EffectCall<T> call)
        where T : CombatCreature, IGoldBoxEffectSubject
    {
        const byte SeeInvisible = (byte)EffectKind.Effect24;
        if (!call.Removed && engine.State.CurrentCreature is { } attacker && (attacker.TypeFlags & 0x45) != 0 &&
            EffectEngine<T>.Find(attacker, SeeInvisible) is null)
        {
            engine.CurrentAttackRoll -= 4;
        }
    }

    // EffBless (CoK 752-756, DKK 695-699): 5 more morale and 1 more on the attack roll.
    private static void Bless<T>(GoldBoxEffectEngine<T> engine, EffectCall<T> call)
        where T : CombatCreature, IGoldBoxEffectSubject
    {
        engine.State.MoraleValue = unchecked((byte)(engine.State.MoraleValue + 5));
        engine.CurrentAttackRoll++;
    }

    // EffInvisible (CoK 985-992, DKK 915-922): unless the current character (the attacker) sees invisible, the creature may not be
    // targeted and the attack roll loses 4. Not on removal.
    private static void Invisible<T>(GoldBoxEffectEngine<T> engine, EffectCall<T> call)
        where T : CombatCreature, IGoldBoxEffectSubject
    {
        const byte SeeInvisible = (byte)EffectKind.Effect24;
        if (!call.Removed && !(engine.State.CurrentCreature is { } viewer && EffectEngine<T>.Find(viewer, SeeInvisible) is not null))
        {
            engine.State.TargetRefused = true;
            engine.CurrentAttackRoll -= 4;
        }
    }

    // EffBlinking (CoK 1116-1122, DKK 1042-1048): in combat, a creature that has used its initiative cannot be targeted, and any
    // attack on it rolls -1.
    private static void Blinking<T>(GoldBoxEffectEngine<T> engine, EffectCall<T> call)
        where T : CombatCreature, IGoldBoxEffectSubject
    {
        if (engine.InCombat && call.Creature.Initiative == 0)
        {
            engine.State.TargetRefused = true;
            engine.CurrentAttackRoll = -1;
        }
    }

    // EffSetAttackDamage (CoK 784-807, DKK 732-754), in combat: the damage is a d6 and the strength damage adjustment plus 2 plus the
    // weapon's plus when the target is adjacent, else a d4 plus 1 plus the plus; the THAC0 is the base one with the strength to-hit
    // bonus close, or the dexterity missile bonus afar.
    // SOURCE DEFECT: both sources leave the weapon's plus unset when nothing is wielded; the port reads 0.
    private static void SetAttackDamage<T>(GoldBoxEffectEngine<T> engine, EffectCall<T> call)
        where T : CombatCreature, IGoldBoxEffectSubject
    {
        if (!engine.InCombat)
        {
            return;
        }

        var creature = call.Creature;
        var plus = engine.Host.WeaponPlus(creature);
        if (engine.Host.Distance(creature, GoldBoxEffectEngine<T>.TargetOf(creature)) < 2)
        {
            engine.State.CurrentDamage = unchecked((byte)(plus + engine.RollDamageDice(1, 6) + creature.StrengthDamageAdjustment + 2));
            creature.AdjustedThac0 = unchecked((byte)(creature.BaseThac0 + creature.StrengthToHitAdjustment));
        }
        else
        {
            engine.State.CurrentDamage = unchecked((byte)(plus + engine.RollDamageDice(1, 4) + 1));
            creature.AdjustedThac0 =
                unchecked((byte)(creature.BaseThac0 + DexterityRules.MissileAdjustment(creature.Character.Dexterity)));
        }
    }

    // EffProtEvil (CoK 809-816, DKK 756-764): against an evil current character (alignments 2, 5, 8) the save is 2 better and the
    // attack roll 2 worse.
    private static void ProtectionFromEvil<T>(GoldBoxEffectEngine<T> engine, EffectCall<T> call)
        where T : CombatCreature, IGoldBoxEffectSubject
    {
        if (engine.State.CurrentCreature?.Alignment is 2 or 5 or 8)
        {
            engine.ChangeSaveRoll(2);
            engine.CurrentAttackRoll -= 2;
        }
    }

    // EffShield (CoK 892-898, DKK 822-828): front armor class 3 at worst (57 as stored), 1 on the save, and Magic Missile does nothing.
    private static void Shield<T>(GoldBoxEffectEngine<T> engine, EffectCall<T> call)
        where T : CombatCreature, IGoldBoxEffectSubject
    {
        call.Creature.FrontArmorClass = Math.Min(call.Creature.FrontArmorClass, 3);
        engine.ChangeSaveRoll(1);
        if (engine.State.CurrentSpellIndex == (byte)SpellKind.MagicMissile)
        {
            engine.State.CurrentDamage = 0;
        }
    }

    // EffDwarfHitBonus (CoK 994-1002, DKK 924-933), in combat: 1 on the attack roll against a target of the kind flag $80 marks.
    private static void DwarfHitBonus<T>(GoldBoxEffectEngine<T> engine, EffectCall<T> call)
        where T : CombatCreature, IGoldBoxEffectSubject
    {
        if (engine.InCombat && GoldBoxEffectEngine<T>.TargetOf(call.Creature) is { } target && (target.TypeFlags & 0x80) != 0)
        {
            engine.CurrentAttackRoll++;
        }
    }

    // EffDwarfGiantDefense (CoK 1270-1276), EffDwarfDefenseBonus (DKK 1117-1123): an attacker (the current character) of the giant
    // kind (flag $04) loses 4 on its attack roll.
    private static void DwarfDefenseBonus<T>(GoldBoxEffectEngine<T> engine, EffectCall<T> call)
        where T : CombatCreature, IGoldBoxEffectSubject
    {
        if (engine.State.CurrentCreature is { } attacker && (attacker.TypeFlags & 0x04) != 0)
        {
            engine.CurrentAttackRoll -= 4;
        }
    }

    // EffBlind (CoK 1056-1062, DKK 976-982): 4 off the attack roll, the armor class (front and rear) and the save.
    private static void Blind<T>(GoldBoxEffectEngine<T> engine, EffectCall<T> call)
        where T : CombatCreature, IGoldBoxEffectSubject
    {
        engine.CurrentAttackRoll -= 4;
        GoldBoxEffectEngine<T>.ChangeArmorClass(call.Creature, 4, 4);
        engine.ChangeSaveRoll(-4);
    }

    // EffBestowCurse (CoK 1110-1114), EffCursed (DKK 1036-1040): 4 off the attack roll and the save.
    private static void Cursed<T>(GoldBoxEffectEngine<T> engine, EffectCall<T> call)
        where T : CombatCreature, IGoldBoxEffectSubject
    {
        engine.CurrentAttackRoll -= 4;
        engine.ChangeSaveRoll(-4);
    }

    // EffPrayer (CoK 1296-1306, DKK 1133-1143): the caster's side (bit $10 of the strength) gets 1 on the save and attack rolls
    // (AddRollBonus, ImproveRolls), the other side loses 1.
    private static void Prayer<T>(GoldBoxEffectEngine<T> engine, EffectCall<T> call)
        where T : CombatCreature, IGoldBoxEffectSubject
    {
        var casterSide = ((call.Node?.Strength ?? 0) & 0x10) / 0x10;
        var change = (int)call.Creature.Side == casterSide ? 1 : -1;
        engine.CurrentAttackRoll += change;
        engine.ChangeSaveRoll(change);
    }

    // EffDisplaced (CoK 1887-1895, DKK 1578-1586): at the start of a fight the cloak is readied again (strength bit $10 cleared); the
    // first attack after that misses (roll -1) and the bit is set.
    private static void Displaced<T>(GoldBoxEffectEngine<T> engine, EffectCall<T> call)
        where T : CombatCreature, IGoldBoxEffectSubject
    {
        if (call.Node is not { } node)
        {
            return;
        }

        if (engine.RoundNumber == 0 && engine.CurrentAttackRoll == 0)
        {
            SetStrength(engine, call.Creature, node, node.Strength & 0x0F);
        }
        else if ((node.Strength & 0x10) == 0)
        {
            engine.CurrentAttackRoll = -1;
            SetStrength(engine, call.Creature, node, node.Strength | 0x10);
        }
    }

    // EffConSpellSave (CoK 1907-1920, DKK 1605-1618): on saves of type 0, 2 and 4 a bonus from the Constitution: 1 for 4-6, 2 for
    // 7-10, 3 for 11-13, 4 for 14-17, 5 for 18-20.
    // SOURCE DEFECT: both sources leave the bonus unset for a Constitution outside 4 to 20; the port adds 0.
    private static void ConstitutionSaveBonus<T>(GoldBoxEffectEngine<T> engine, EffectCall<T> call)
        where T : CombatCreature, IGoldBoxEffectSubject
    {
        if (engine.State.CurrentSaveType is 4 or 2 or 0)
        {
            engine.ChangeSaveRoll(call.Creature.Constitution switch
            {
                >= 4 and <= 6 => 1,
                >= 7 and <= 10 => 2,
                >= 11 and <= 13 => 3,
                >= 14 and <= 17 => 4,
                >= 18 and <= 20 => 5,
                _ => 0,
            });
        }
    }

    // EffAttackPenaltyTwo (CoK 2099-2102), EffEvilStenchPenalty (DKK 1819-1822).
    private static void EvilStenchPenalty<T>(GoldBoxEffectEngine<T> engine, EffectCall<T> call)
        where T : CombatCreature, IGoldBoxEffectSubject => engine.CurrentAttackRoll -= 2;

    /// <summary>Changes the strength of the creature's effect.</summary>
    internal static void SetStrength<T>(GoldBoxEffectEngine<T> engine, T creature, Effect node, int strength)
        where T : CombatCreature, IGoldBoxEffectSubject =>
        engine.ChangeNode(creature, node, node.With(copy => copy.Strength = unchecked((byte)strength)));
}
