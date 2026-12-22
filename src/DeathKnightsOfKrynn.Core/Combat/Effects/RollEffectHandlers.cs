using DeathKnightsOfKrynn.Core.Characters;

namespace DeathKnightsOfKrynn.Core.Combat;

/// <summary>
/// The effect handlers that act on the attack roll (condition 10 for the attacker, 16 for the defender) and the saving throw
/// (condition 12) (effhndlr.pas, DKK). They read and write the roll in <see cref="CombatState.CurrentAttackRoll"/> and the save
/// in <see cref="EffectState.CurrentSaveRoll"/>.
/// </summary>
// Unimplemented: Dancing (57), whose only handler effect is 4 worse armor class on every condition it answers (7, 9, 11, 12) and
// which depends on RecalcStats putting the armor class back each turn; and the armor class conditions (11), so Shield, Barkskin,
// Protection from Evil and the others change armor class here only through the saving throw, as the source's handlers do, until
// the next RecalcStats. Also the damage side (conditions 4, 5, 6, 20) of the handlers that have one.
internal static class RollEffectHandlers
{
    private const byte Bless = 1;
    private const byte FixedDiceAttack = 7;
    private const byte ProtectionFromEvil = 8;
    private const byte ResistCold = 10;
    private const byte Shield = 17;
    private const byte ResistFire = 20;
    private const byte DwarfThac0 = 26;
    private const byte Blind = 33;
    private const byte Cursed = 36;
    private const byte ProtectionFromEvilRadius = 45;
    private const byte DwarfArmorClassVsGiants = 47;
    private const byte Barkskin = 48;
    private const byte Prayer = 49;
    private const byte FireShieldHot = 50;
    private const byte FireShieldCold = 54;
    private const byte ConstitutionSaveBonus = 94;
    private const byte ImmunePoisonHold = 99;
    private const byte MagicCloak = 89;
    private const byte BlindedBySmoke = 108;
    private const byte EvilStenchPenalty = 118;

    private const byte MagicMissile = 15;
    private const byte Poisoned = 55;
    private const byte Held = 52;

    public static void Register(EffectEngine engine)
    {
        engine.Register(FixedDiceAttack, SetAttackDamage);
        engine.Register(ProtectionFromEvil, ProtEvil);
        engine.Register(ProtectionFromEvilRadius, ProtEvil);
        engine.Register(ResistCold, ResistColdHandler);
        engine.Register(ResistFire, ResistFireHandler);
        engine.Register(Shield, ShieldHandler);
        engine.Register(DwarfThac0, DwarfHitBonus);
        engine.Register(Blind, BlindHandler);
        engine.Register(Cursed, CursedHandler);
        engine.Register(DwarfArmorClassVsGiants, DwarfDefenseBonus);
        engine.Register(Barkskin, BarkskinHandler);
        engine.Register(Prayer, PrayerHandler);
        engine.Register(FireShieldHot, FireShieldHotHandler);
        engine.Register(FireShieldCold, FireShieldColdHandler);
        engine.Register(MagicCloak, Displaced);
        engine.Register(ConstitutionSaveBonus, ConSpellSave);
        engine.Register(ImmunePoisonHold, ImmuneParalysisPoison);
        engine.Register(BlindedBySmoke, BlindedBySmokeHandler);
        engine.Register(EvilStenchPenalty, EvilStenchPenaltyHandler);
    }

    /// <summary>EffHndlr.ImproveRolls (effhndlr.pas:689-693): 1 on the save and 1 on the attack roll.</summary>
    internal static void ImproveRolls(EffectEngine engine)
    {
        SaveRoll(engine, 1);
        engine.Combat.CurrentAttackRoll++;
    }

    private static void SaveRoll(EffectEngine engine, int change) =>
        engine.State.CurrentSaveRoll = unchecked((byte)(engine.State.CurrentSaveRoll + change));

    internal static void ChangeArmorClass(RoundCreature creature, int shownChange, int rearShownChange)
    {
        var combat = creature.Character.Combat;
        creature.Character = creature.Character with
        {
            Combat = combat with
            {
                FrontArmorClass = combat.FrontArmorClass + shownChange,
                RearArmorClass = combat.RearArmorClass + rearShownChange,
            },
        };
    }

    // EffSetAttackDamage (fixed dice attack), in combat: the damage is a d6 and the strength damage adjustment plus 2 plus the
    // weapon's plus when the target is adjacent, else a d4 plus 1 plus the plus; the THAC0 is the base one with the strength
    // to-hit bonus close, or the dexterity missile bonus afar.
    // SOURCE DEFECT: effhndlr.pas leaves weaponPlus unset when nothing is wielded; the port reads 0.
    private static void SetAttackDamage(EffectEngine engine, EffectCall call)
    {
        if (!engine.Combat.InCombat)
        {
            return;
        }

        var creature = call.Creature;
        var plus = engine.Services.WeaponPlus(creature);
        var distance = engine.Services.Distance(creature, creature.Target);
        var character = creature.Character;
        byte thac0;
        if (distance < 2)
        {
            engine.State.CurrentDamage = unchecked((byte)(plus + (engine.Roll(1, 6) + CharacterStats.StrDamageAdjust(character) + 2)));
            thac0 = unchecked((byte)(character.Combat.BaseThac0 + CharacterStats.StrToHitAdjust(character)));
        }
        else
        {
            engine.State.CurrentDamage = unchecked((byte)(plus + (engine.Roll(1, 4) + 1)));
            var dexterity = character.Abilities[(int)AbilityIndex.Dexterity].Current;
            thac0 = unchecked((byte)(character.Combat.BaseThac0 + RoundStart.DexMissileAdjust(dexterity)));
        }

        creature.Character = character with { Combat = character.Combat with { AdjustedThac0 = thac0 } };
    }

    // EffProtEvil: against an evil current character (alignments 2, 5, 8) the save is 2 better and the attack roll 2 worse.
    private static void ProtEvil(EffectEngine engine, EffectCall call)
    {
        if (engine.State.CurrentCreature?.Character.Identity.Alignment is 2 or 5 or 8)
        {
            SaveRoll(engine, 2);
            engine.Combat.CurrentAttackRoll -= 2;
        }
    }

    // EffResistCold: against cold ($02) half the damage and 3 on the save.
    private static void ResistColdHandler(EffectEngine engine, EffectCall call)
    {
        if ((engine.State.ElementMask & 0x02) != 0)
        {
            engine.State.CurrentDamage /= 2;
            SaveRoll(engine, 3);
        }
    }

    // EffResistFire: against fire ($01), not on removal, the same.
    private static void ResistFireHandler(EffectEngine engine, EffectCall call)
    {
        if (!call.Removed && (engine.State.ElementMask & 0x01) != 0)
        {
            engine.State.CurrentDamage >>= 1;
            SaveRoll(engine, 3);
        }
    }

    // EffShield: armor class 3 at best (the stored 57), 1 on the save, and Magic Missile does nothing.
    private static void ShieldHandler(EffectEngine engine, EffectCall call)
    {
        var combat = call.Creature.Character.Combat;
        if (combat.FrontArmorClass > 3)
        {
            ChangeArmorClass(call.Creature, 3 - combat.FrontArmorClass, 0);
        }

        SaveRoll(engine, 1);
        if (engine.State.CurrentSpellIndex == MagicMissile)
        {
            engine.State.CurrentDamage = 0;
        }
    }

    // EffDwarfHitBonus, in combat: 1 on the attack roll against a target of the kind flag $80 marks.
    private static void DwarfHitBonus(EffectEngine engine, EffectCall call)
    {
        if (engine.Combat.InCombat && call.Creature.Target is { } target && (target.Character.Identity.TypeFlags & 0x80) != 0)
        {
            engine.Combat.CurrentAttackRoll++;
        }
    }

    // EffBlind: 4 off the attack roll, the armor class (front and rear) and the save.
    private static void BlindHandler(EffectEngine engine, EffectCall call)
    {
        engine.Combat.CurrentAttackRoll -= 4;
        ChangeArmorClass(call.Creature, 4, 4);
        SaveRoll(engine, -4);
    }

    // EffCursed: 4 off the attack roll and the save.
    private static void CursedHandler(EffectEngine engine, EffectCall call)
    {
        engine.Combat.CurrentAttackRoll -= 4;
        SaveRoll(engine, -4);
    }

    // EffDwarfDefenseBonus: an attacker (the current character) of the giant kind (flag $04) loses 4 on its attack roll.
    private static void DwarfDefenseBonus(EffectEngine engine, EffectCall call)
    {
        if (engine.State.CurrentCreature is { } attacker && (attacker.Character.Identity.TypeFlags & 0x04) != 0)
        {
            engine.Combat.CurrentAttackRoll -= 4;
        }
    }

    // EffBarkskin: armor class 1 better front and rear, and 1 on the save unless the spell's save is type 4.
    // PORT DEFECT: effhndlr.pas reads the spell table's saveType for the current spell, which is not ported; the port takes it
    // as not 4 (Services.SpellSaveType), so the save gets the 1 whenever a spell is current.
    private static void BarkskinHandler(EffectEngine engine, EffectCall call)
    {
        ChangeArmorClass(call.Creature, -1, -1);
        if (engine.State.CurrentSpellIndex == 0 || engine.Services.SpellSaveType(engine.State.CurrentSpellIndex) != 4)
        {
            SaveRoll(engine, 1);
        }
    }

    // EffPrayer: the caster's side (bit $10 of the strength) gets 1 on the save and attack rolls, the other side loses 1.
    private static void PrayerHandler(EffectEngine engine, EffectCall call)
    {
        var casterSide = ((call.Node?.Strength ?? 0) & 0x10) / 0x10;
        if (call.Creature.Character.Combat.Side == casterSide)
        {
            ImproveRolls(engine);
        }
        else
        {
            engine.Combat.CurrentAttackRoll--;
            SaveRoll(engine, -1);
        }
    }

    // EffFireShieldHot: 2 on a save against cold; fire damage doubles when the last save was failed.
    private static void FireShieldHotHandler(EffectEngine engine, EffectCall call)
    {
        if ((engine.State.ElementMask & 0x02) != 0)
        {
            SaveRoll(engine, 2);
        }
        else if ((engine.State.ElementMask & 0x01) != 0 && !engine.State.CurrentSaveResult)
        {
            engine.State.CurrentDamage = unchecked((byte)(engine.State.CurrentDamage * 2));
        }
    }

    // EffFireShieldCold: 2 on a save against fire; cold damage doubles.
    // SOURCE DEFECT: effhndlr.pas:1155 tests GDVars.recentlySaved, the game-saved flag, where the hot shield tests the save result.
    private static void FireShieldColdHandler(EffectEngine engine, EffectCall call)
    {
        if ((engine.State.ElementMask & 0x01) != 0)
        {
            SaveRoll(engine, 2);
        }
        else if ((engine.State.ElementMask & 0x02) != 0 && !engine.State.RecentlySaved)
        {
            engine.State.CurrentDamage = unchecked((byte)(engine.State.CurrentDamage * 2));
        }
    }

    // EffDisplaced (Magic Cloak): at the start of a fight the cloak is readied again (strength bit $10 cleared); the first
    // attack after that misses (roll -1) and the bit is set.
    private static void Displaced(EffectEngine engine, EffectCall call)
    {
        if (call.Node is not { } node)
        {
            return;
        }

        if (engine.Combat.RoundNumber == 0 && engine.Combat.CurrentAttackRoll == 0)
        {
            EffectEngine.ReplaceNode(call.Creature, node, node with { Strength = (byte)(node.Strength & 0x0F) });
        }
        else if ((node.Strength & 0x10) == 0)
        {
            engine.Combat.CurrentAttackRoll = -1;
            EffectEngine.ReplaceNode(call.Creature, node, node with { Strength = (byte)(node.Strength | 0x10) });
        }
    }

    // EffConSpellSave: on saves of type 0, 2 and 4 a bonus from the Constitution: 1 for 4-6, 2 for 7-10, 3 for 11-13, 4 for 14-17,
    // 5 for 18-20.
    // SOURCE DEFECT: effhndlr.pas:1609-1617 leaves the bonus unset for a Constitution outside 4 to 20; the port adds 0.
    private static void ConSpellSave(EffectEngine engine, EffectCall call)
    {
        if (engine.State.CurrentSaveType is 4 or 2 or 0)
        {
            var constitution = call.Creature.Character.Abilities[(int)AbilityIndex.Constitution].Current;
            SaveRoll(engine, constitution switch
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

    // EffImmuneParalysisPoison: poison and hold are nullified, and a save against poison (type 0) is a sure one.
    private static void ImmuneParalysisPoison(EffectEngine engine, EffectCall call)
    {
        NullifyAttack(engine, Poisoned);
        NullifyAttack(engine, Held);
        if (engine.State.CurrentSaveType == 0)
        {
            engine.State.CurrentSaveRoll = 100;
        }
    }

    // effhndlr.pas:646-652 NullifyAttack: the effect being added (or any, for 0) does nothing.
    private static void NullifyAttack(EffectEngine engine, byte effectId)
    {
        if (effectId == 0 || engine.State.CurrentEffectId == effectId)
        {
            engine.State.CurrentDamage = 0;
            engine.State.CurrentEffectId = 0;
        }
    }

    // EffBlindedBySmoke: 2 off the damage and the attack roll.
    private static void BlindedBySmokeHandler(EffectEngine engine, EffectCall call)
    {
        engine.State.CurrentDamage = unchecked((byte)(engine.State.CurrentDamage - 2));
        engine.Combat.CurrentAttackRoll -= 2;
    }

    private static void EvilStenchPenaltyHandler(EffectEngine engine, EffectCall call) => engine.Combat.CurrentAttackRoll -= 2;
}
