using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Combat;
using ModernGoldBox.Core.Items;
using ModernGoldBox.Core.Magic;

namespace PoolOfRadiance.Core.Combat;

/// <summary>The handlers that cancel or change damage and affects and differ from the shared ones.</summary>
public sealed partial class PoolEffectEngine
{
    private const byte Fire = 0x01;
    private const byte Cold = 0x02;
    private const byte Electricity = 0x04;
    private const byte Magic = 0x08;
    private const byte Acid = 0x10;
    private const byte SilverNameId = 0xB1;
    private const byte HolyWaterType = 0x55;
    private const byte OilFlaskType = 0x56;

    private void RegisterResistances()
    {
        // ReduceFireDamageByRoll: 2 less for each die, not below one a die; 4 on the save.
        On(0x3D, (_, _, _) =>
        {
            if ((State.ElementMask & Fire) != 0)
            {
                ReducePerDie(2);
                ChangeSaveRoll(4);
                if ((State.ElementMask & Magic) == 0)
                {
                    NullifyAttack(0);
                }
            }
        });

        // ImmuneToMagicMissileAndElectricity.
        On(0x5B, (creature, _, _) =>
        {
            if (State.CurrentSpellIndex == (byte)SpellKind.MagicMissile)
            {
                NullifyAttack(0);
                Say(creature, "is unaffected");
            }
            else if ((State.ElementMask & Electricity) != 0)
            {
                NullifyAttack(0);
            }
        });

        // HalveFireDamageNoSave, HalveElectricityDamage and HalveColdDamageNoSave.
        On(0x5D, (_, _, _) => HalveAgainst(Fire));
        On(0x72, (_, _, _) => HalveAgainst(Electricity));
        On(0x76, (_, _, _) => HalveAgainst(Cold));

        // CancelDamageUnlessMagicSlotItem: only a magic or silver weapon hurts.
        On(0x60, (_, _, _) =>
        {
            if (Weapon() is not { } item || (item.Plus == 0 && item.NameIds[2] != SilverNameId))
            {
                State.CurrentDamage = 0;
            }
        });

        // CancelColdDamage, CancelFireDamage and ReduceFireDamageOnePerDie.
        On(0x6E, (_, _, _) => CancelAgainst(Cold));
        On(0x70, (_, _, _) => CancelAgainst(Fire));
        On(0x71, (_, _, _) =>
        {
            if ((State.ElementMask & Fire) != 0)
            {
                ReducePerDie(1);
            }
        });

        // HalveDamageByFirstSlotItemRow and HalveDamageForEnchantedSlotItem.
        On(0x73, (_, _, _) =>
        {
            if (Weapon() is { } item && host.FindDamagingWeapon(State.CurrentCreature!) is { } row &&
                (row.WeaponClass == 0 || (row.WeaponClass & 1) != 0))
            {
                State.CurrentDamage /= 2;
            }
        });
        On(0x74, (_, _, _) =>
        {
            if (Weapon() is { Plus: > 0 })
            {
                State.CurrentDamage /= 2;
            }
        });

        // SetDamageFromHolyWater: 1d6 + 1.
        On(0x75, (_, _, _) =>
        {
            if (Held() is { Type: HolyWaterType })
            {
                State.CurrentDamage = unchecked((byte)(RollDamageDice(1, 6) + 1));
            }
        });

        // AvoidDistantAttackByChance, and AvoidDistantAttackForBoulder (the item types $57 and $58).
        On(0x68, (creature, _, _) => AvoidDistantAttack(creature, 60));
        On(0x78, (creature, _, _) =>
        {
            if (Held() is { Type: 0x57 or 0x58 })
            {
                AvoidDistantAttack(creature, 50);
            }
        });

        // RollMagicResistance: 50 percent and 15 percent, 5 more for each level the caster is short of 11.
        On(0x69, (_, _, _) => ResistMagic(50));
        On(0x6A, (_, _, _) => ResistMagic(15));

        // SetDamageFromOilFlask: 3d8, and a point a die more against magic or fire.
        On(0x7A, (_, _, _) =>
        {
            if (Held() is { Type: OilFlaskType })
            {
                State.CurrentDamage = RollDamageDice(3, 8);
            }

            if ((State.ElementMask & (Fire | Magic)) != 0)
            {
                State.CurrentDamage = unchecked((byte)(State.CurrentDamage + State.CurrentDiceCount));
            }
        });

        // HalveOrCancelDamageForUnenchantedSlotItem: silver does half, another plain weapon nothing.
        On(0x7B, (_, _, _) =>
        {
            var item = Weapon();
            if (item is { Plus: 0 } && item.NameIds[2] == SilverNameId)
            {
                State.CurrentDamage /= 2;
            }
            else if (item is null or { Plus: 0 })
            {
                State.CurrentDamage = 0;
            }
        });

        // ImmuneToCharmSleepHoldAndPoison.
        On(0x7D, (_, _, _) =>
        {
            NullifyAttack((byte)EffectKind.Charm);
            NullifyAttack((byte)EffectKind.Sleep);
            NullifyAttack((byte)EffectKind.Held);
            NullifyAttack((byte)EffectKind.Poisoned);
            if (State.CurrentSaveType == 0)
            {
                State.CurrentSaveRoll = 100;
            }
        });
    }

    // FirstSlotItem of the attacker (SelectedCharacter): null with nothing in hand.
    private Item? Weapon() => State.CurrentCreature is { } attacker && host.ReadiedWeapon(attacker) is not null
        ? host.AttackItem(attacker)
        : null;

    private Item? Held() => State.CurrentCreature is { } attacker ? host.ReadiedWeapon(attacker) : null;

    private void HalveAgainst(byte element)
    {
        if ((State.ElementMask & element) != 0)
        {
            State.CurrentDamage /= 2;
        }
    }

    private void CancelAgainst(byte element)
    {
        if ((State.ElementMask & element) != 0)
        {
            NullifyAttack(0);
        }
    }

    private void ReducePerDie(int points)
    {
        for (var die = 0; die < State.CurrentDiceCount; die++)
        {
            State.CurrentDamage = unchecked((byte)(State.CurrentDamage - points));
            if (State.CurrentDamage < State.CurrentDiceCount)
            {
                State.CurrentDamage = State.CurrentDiceCount;
            }
        }
    }

    private void AvoidDistantAttack(PoolCreature creature, int chance)
    {
        if (Held() is not null && host.Distance(State.CurrentCreature!, creature) > 1 && Roll(1, 100) <= chance)
        {
            Say(creature, "Avoids it");
            State.CurrentDamage = 0;
            CurrentAttackRoll = -1;
        }
    }

    // DECIDED (user, 2026-12-29): the threshold is a Byte (OVL12.PAS, RollMagicResistance), so a caster low enough makes it
    // wrap below zero into a sure resistance; it stops at 0.
    private void ResistMagic(int chance)
    {
        var level = host.CasterLevel(State.CurrentSpellIndex);
        var threshold = Math.Clamp(chance - (5 * (11 - level)), 0, byte.MaxValue);
        if (State.CurrentEffectId == 0 && (State.ElementMask & Magic) == 0)
        {
            return;
        }

        if (Roll(1, 100) <= threshold)
        {
            NullifyAttack(0);
        }
    }
}
