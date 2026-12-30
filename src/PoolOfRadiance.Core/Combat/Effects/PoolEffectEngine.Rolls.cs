using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Combat;
using ModernGoldBox.Core.Magic;
using PoolOfRadiance.Core.Characters;

namespace PoolOfRadiance.Core.Combat;

/// <summary>The handlers of the attack roll, the armor class and the saving throw that differ from the shared ones.</summary>
public sealed partial class PoolEffectEngine
{
    private const byte CreatureHumanoid = 1;
    private const byte CreatureUndead = 4;
    private const byte CreatureTypeNine = 9;
    private const byte CreatureTroll = 10;
    private const byte CreatureStirge = 12;
    private const int ArmorClassOffset = 60;

    // POOLVARS.PAS:878-917, the names the affect handlers compare.
    private static readonly string[] KoboldGoblinNames = ["KOBOLD", "KOBOLD LEADER", "GOBLIN", "GOBLIN LEADER"];

    private static readonly string[] OrcGoblinHobgoblinNames =
        ["ORC", "ORC LEADER", "GOBLIN", "GOBLIN LEADER", "HOBGOBLIN", "HOBGOBLIN CHIEF", "GAGOOL", "MACE"];

    // SOURCE DEFECT: OVL12.PAS:1199-1208 (ovl12:11F9) loops over eight names of a table of five and reads the turning
    // table as the last three; C# compares the five.
    private static readonly string[] OgreTrollGiantNames =
        ["OGRE", "OGRE LEADER", "TROLL", "FIRE GIANT", "HILL GIANT"];

    private void RegisterRolls()
    {
        // OVL12.PAS, LowerAttackAndMorale.
        On(0x02, (_, _, _) =>
        {
            State.MoraleValue = (byte)Math.Max(0, State.MoraleValue - 5);
            CurrentAttackRoll--;
        });

        // BoostAttackAgainstUndead: 2 on the attack and the damage.
        On(0x03, (creature, _, _) =>
        {
            if (Foe(creature)?.Member.CreatureType == CreatureUndead)
            {
                CurrentAttackRoll += 2;
                State.CurrentDamage = unchecked((byte)(State.CurrentDamage + 2));
            }
        });

        // BoostFireAttackByTarget, the Flame Tongue: more against some, and the damage becomes magical fire.
        On(0x06, (creature, _, _) =>
        {
            var bonus = Foe(creature)?.Member.CreatureType switch
            {
                CreatureTroll => 1,
                CreatureTypeNine or CreatureStirge => 2,
                CreatureUndead => 3,
                _ => 0,
            };
            CurrentAttackRoll += bonus;
            State.CurrentDamage = unchecked((byte)(State.CurrentDamage + bonus));
            State.ElementMask = 0x09;
        });

        // ShiftAttackToSaveVsGood.
        On(0x09, (_, _, _) => AgainstGood());
        On(0x2E, (_, _, _) => AgainstGood());

        // BoostAttackVsKoboldGoblin and BoostAttackVsOrcGoblinHobgoblin: one more for each name that matches.
        On(0x12, (creature, _, _) => BonusByName(creature, KoboldGoblinNames));
        On(0x1A, (creature, _, _) => BonusByName(creature, OrcGoblinHobgoblinNames));

        // InvisibleTargetHardToHit: the veto and the 4 off the roll, unless the attacker sees invisible.
        // DECIDED (user, 2026-12-29): OVL12.PAS:596-603 (ovl12:0918) takes the 4 off even an attacker that detects
        // invisibility; it does not, as in the Krynn games.
        On(0x19, (_, _, _) =>
        {
            if (State.CurrentCreature is not { } attacker || Affect(attacker, 0x18) is null)
            {
                State.TargetRefused = true;
                CurrentAttackRoll -= 4;
            }
        });

        // InvisibleTargetCannotBeTargeted.
        On(0x47, (_, _, _) =>
        {
            State.TargetRefused = true;
            CurrentAttackRoll -= 4;
        });

        // RaiseAttackAndSave.
        On(0x23, (_, _, _) =>
        {
            ChangeSaveRoll(1);
            CurrentAttackRoll++;
        });

        // SetAttackMissIfTurnPending, Blinking: once the creature's turn is over.
        // DECIDED (user, 2026-12-29): OVL12.PAS, SetAttackMissIfTurnPending blinks before the creature has acted; it blinks
        // after, as in the Krynn games.
        On(0x25, (creature, _, _) =>
        {
            if (InCombat && creature.Initiative == 0)
            {
                State.TargetRefused = true;
                CurrentAttackRoll = -1;
            }
        });

        // LowerAttackVsOgreTrollGiant: a large humanoid attacker loses 4.
        // DECIDED (user, 2026-12-29): OVL12.PAS:1199-1208 compares the names with the defender's own target; the attacker's
        // name is compared.
        On(0x2F, (_, _, _) =>
        {
            if (State.CurrentCreature is { } attacker && attacker.Member.CreatureType == CreatureHumanoid &&
                (attacker.Member.CombatSize & 0x7F) == 2)
            {
                CurrentAttackRoll -= 4 * OgreTrollGiantNames.Count(name => attacker.Member.Name == name);
            }
        });

        // LowerAttackIfSelectedIsBugbearOrGnoll.
        On(0x30, (_, _, _) =>
        {
            if (State.CurrentCreature?.Member is { CreatureType: CreatureHumanoid, Name: "BUGBEAR" or "GNOLL" })
            {
                CurrentAttackRoll -= 4;
            }
        });

        // DwarfHalflingPoisonSaveBonus: against paralysis and poison only.
        On(0x5A, (creature, _, _) => ConstitutionBonus(creature, State.CurrentSaveType == 0));

        // DwarfGnomeHalflingWandSpellSaveBonus: against wands and spells.
        On(0x61, (creature, _, _) => ConstitutionBonus(creature, State.CurrentSaveType is 2 or 4));

        // VetoTargetWithMirrorOrWoodenHolySymbol.
        On(0x7E, (creature, _, _) =>
        {
            if (Foe(creature) is { } foe && foe.Member.Items.Any(item => item.Equipped && Repels(item.NameIds)))
            {
                State.TargetRefused = true;
            }
        });
    }

    // A wooden holy symbol ($98 with third name $FC), or a mirror ($76).
    private static bool Repels(IReadOnlyList<byte> names) =>
        names.Any(name => name == 0x76 || (name == 0x98 && names[2] == 0xFC));

    private void AgainstGood()
    {
        if (State.CurrentCreature?.Member.Alignment is
            Alignment.LawfulGood or Alignment.NeutralGood or Alignment.ChaoticGood)
        {
            ChangeSaveRoll(2);
            CurrentAttackRoll -= 2;
        }
    }

    private void BonusByName(PoolCreature creature, string[] names)
    {
        if (Foe(creature)?.Member is { CreatureType: CreatureHumanoid, CombatSize: 1 } foe)
        {
            CurrentAttackRoll += names.Count(name => foe.Name == name);
        }
    }

    // SOURCE DEFECT (C# requirement): OVL12.PAS leaves the bonus unset for a Constitution outside 4 to 20; the port adds 0.
    private void ConstitutionBonus(PoolCreature creature, bool applies)
    {
        if (applies)
        {
            ChangeSaveRoll(creature.Member.Score(Ability.Constitution) switch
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

    // The armor class bytes are 60 less the one shown; a handler sets the stored byte.
    private static void SetStoredArmorClass(PoolCreature creature, int stored)
    {
        creature.Member.Combat.ArmorClass = unchecked((byte)stored);
        creature.Member.Combat.RearArmorClass = unchecked((byte)stored);
    }

    // CoughStopsCasting: no items or casting; the rear armor class, 2 worse but never better than 50, is used all round.
    private void Cough(PoolCreature creature)
    {
        if (creature.CanUseItem)
        {
            Say(creature, "is coughing");
        }

        creature.CanUseItem = false;
        creature.CanCast = false;
        host.RecalcStats(creature);
        var rear = (int)creature.Member.Combat.RearArmorClass;
        SetStoredArmorClass(creature, rear > ArmorClassOffset - 8 ? rear - 2 : ArmorClassOffset - 10);
    }
}
