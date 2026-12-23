using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;
using DeathKnightsOfKrynn.Core.Items;

namespace DeathKnightsOfKrynn.Core.Characters;

/// <summary>What <see cref="CharacterStats.Recalculate"/> works out: the character, and GDVars.equippedWeight.</summary>
/// <param name="Character">The character with its derived figures set.</param>
/// <param name="EquippedWeight">The weight of what is readied (GDVars.equippedWeight), a Word.</param>
public sealed record StatsResult(DeathKnightsCharacter Character, ushort EquippedWeight);

/// <summary>
/// charhlp.pas (DKK): RecalcStats (693-784) with the routines it calls: DexterityArmorAdjustment (836-850),
/// StrToHitAdjust (888-904), StrDamageAdjust (906-924), WeaponAdjust (338-374) and AddItemArmorAdjust (407-438).
/// </summary>
public static class CharacterStats
{
    private const int ArmorClassOffset = 60;
    private const int QuarrelsSlot = 12;
    private const int ArrowsSlot = 11;

    /// <summary>charhlp.pas:836-850.</summary>
    public static sbyte DexterityArmorAdjustment(byte dexterity) => dexterity switch
    {
        >= 1 and <= 3 => -4,
        >= 4 and <= 6 => (sbyte)(dexterity - 7),
        >= 15 and <= 18 => (sbyte)(dexterity - 14),
        19 or 20 => 4,
        >= 21 and <= 23 => 5,
        24 or 25 => 6,
        _ => 0,
    };

    /// <summary>charhlp.pas:888-904. Zero unless the character takes Strength bonuses.</summary>
    public static sbyte StrToHitAdjust(DeathKnightsCharacter character)
    {
        ArgumentNullException.ThrowIfNull(character);
        if (!character.Combat.UsesStrength)
        {
            return 0;
        }

        var strength = CharacterMovement.TranslatedStrength(character);
        return strength switch
        {
            >= 1 and <= 3 => -3,
            4 or 5 => -2,
            6 or 7 => -1,
            >= 17 and <= 19 => 1,
            >= 20 and <= 22 => 2,
            >= 23 and <= 25 => 3,
            26 or 27 => 4,
            >= 28 and <= 30 => (sbyte)(strength - 23),
            _ => 0,
        };
    }

    /// <summary>charhlp.pas:906-924. Zero unless the character takes Strength bonuses.</summary>
    public static sbyte StrDamageAdjust(DeathKnightsCharacter character)
    {
        ArgumentNullException.ThrowIfNull(character);
        if (!character.Combat.UsesStrength)
        {
            return 0;
        }

        var strength = CharacterMovement.TranslatedStrength(character);
        return strength switch
        {
            1 or 2 => -2,
            >= 3 and <= 5 => -1,
            16 => 1,
            >= 17 and <= 19 => (sbyte)(strength - 16),
            >= 20 and <= 29 => (sbyte)(strength - 17),
            30 => 14,
            _ => 0,
        };
    }

    /// <summary>
    /// charhlp.pas:RecalcStats (693-784): works out what the items and abilities give the character: item count and
    /// weight carried, the hands in use, the damage dice and THAC0 of the readied weapon, the armor class figures, the
    /// saving throw bonus and the movement.
    /// </summary>
    /// <param name="partyMoveModifier">zone1^.modPartyMove (the byte at $7F72), for <see cref="CharacterMovement.Recalculate"/>.</param>
    // PORT DEFECT: the source keeps equipped[] on the character until the next RecalcStats; the port derives it from the
    // items when asked (EquippedSlots.Of), which is the same thing right after this routine and differs only between a
    // change to the items and the next call.
    // The source's loop that calls ArmorMoveAdjust on each readied item (charhlp.pas:757-763) only sets
    // currentMovement, which RecalcMovement then sets again, so it is not repeated.
    // The arithmetic is on Bytes, ShortInts and Words with range checks off, so every step wraps.
    public static StatsResult Recalculate(DeathKnightsCharacter character, BaseItemTable table, byte partyMoveModifier)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(table);
        unchecked
        {
            var slots = EquippedSlots.Of(character, table);
            ushort encumbrance = 0;
            ushort equippedWeight = 0;
            foreach (var item in character.Items)
            {
                var itemWeight = item.Weight;
                if (item.Quantity > 0)
                {
                    itemWeight = (ushort)(item.Quantity * itemWeight);
                }

                encumbrance = (ushort)(encumbrance + itemWeight);
                if (item.Equipped)
                {
                    equippedWeight = (ushort)(equippedWeight + itemWeight);
                }
            }

            // coins[4..6] are the three kinds of money DKK has.
            encumbrance = (ushort)(encumbrance + character.Money.Steel);
            encumbrance = (ushort)(encumbrance + character.Money.Gems);
            encumbrance = (ushort)(encumbrance + character.Money.Jewelry);

            var combat = character.Combat;
            var current = combat.Current.ToArray();
            for (var index = 0; index < 2; index++)
            {
                current[index] = current[index] with
                {
                    Rolls = combat.Unarmed[index].Rolls,
                    Dice = combat.Unarmed[index].Dice,
                    Modifier = combat.Unarmed[index].Modifier,
                };
            }

            var adjustments = new sbyte[5];
            var magicBody = false;
            sbyte saveBonus = 0;
            var thac0 = combat.BaseThac0;
            adjustments[0] = DexterityArmorAdjustment(character.Abilities[(int)AbilityIndex.Dexterity].Current);
            var weapon = slots[0];
            if (weapon is null)
            {
                thac0 = (byte)(StrToHitAdjust(character) + thac0);
                current[0] = current[0] with { Modifier = (sbyte)(StrDamageAdjust(character) + current[0].Modifier) };
            }
            else
            {
                (thac0, current[0]) = WeaponAdjust(character, table, slots, weapon, current[0]);
            }

            foreach (var item in character.Items.Where(item => item.Equipped))
            {
                AddItemArmorAdjust(table[item.Type], item, adjustments, ref magicBody, ref saveBonus);
            }

            if (magicBody)
            {
                adjustments[3] = 0;
            }

            // The character holds armor class as it is shown, 60 minus the byte the source stores (charhlp.pas:616-625).
            var armorClass = (byte)(ArmorClassOffset - combat.BaseArmorClass);
            if (adjustments[4] < armorClass)
            {
                adjustments[4] = (sbyte)armorClass;
            }

            armorClass = 0;
            for (var index = 4; index >= 0; index--)
            {
                armorClass = (byte)(armorClass + adjustments[index]);
            }

            var rear = (byte)(adjustments[4] + adjustments[2] + adjustments[3] - 1 - 1);
            var rebuilt = character with
            {
                Encumbrance = encumbrance,
                ItemCount = (byte)character.Items.Count,
                Combat = combat with
                {
                    HandsEquipped = slots.HandsEquipped,
                    Current = current,
                    SaveBonus = saveBonus,
                    FrontArmorClass = ArmorClassOffset - armorClass,
                    RearArmorClass = ArmorClassOffset - rear,
                    AdjustedThac0 = thac0,
                },
            };
            var movement = CharacterMovement.Recalculate(rebuilt, table, partyMoveModifier);
            var result = movement.Character with
            {
                Combat = movement.Character.Combat with { CurrentMovement = (byte)(movement.Rate / 2) },
            };
            return new StatsResult(result, equippedWeight);
        }
    }

    // charhlp.pas:338-374. Sets THAC0 and the first damage entry from the readied weapon.
    private static (byte Thac0, AttackProfile Profile) WeaponAdjust(
        DeathKnightsCharacter character,
        BaseItemTable table,
        EquippedSlots slots,
        Item weapon,
        AttackProfile profile)
    {
        unchecked
        {
            var info = table[weapon.Type];
            var thac0 = character.Combat.BaseThac0;
            if ((info.Flags & 0x02) != 0)
            {
                thac0 = (byte)(RoundStart.DexMissileAdjust(character.Abilities[(int)AbilityIndex.Dexterity].Current) + thac0);
            }

            var modifier = (sbyte)info.DamageModifier;
            if ((info.Flags & 0x04) != 0)
            {
                thac0 = (byte)(StrToHitAdjust(character) + thac0);
                modifier = (sbyte)(StrDamageAdjust(character) + modifier);
            }

            var plus = weapon.Plus;
            if (info.Flags > 0x7F && slots[QuarrelsSlot] is { } quarrels)
            {
                plus = (sbyte)(plus + quarrels.Plus);
            }

            if ((info.Flags & 0x01) > 0 && slots[ArrowsSlot] is { } arrows)
            {
                plus = (sbyte)(plus + arrows.Plus);
            }

            modifier = (sbyte)(modifier + plus);
            var race = character.Identity.Race;
            if ((race is Race.SilvanestiElf or Race.QualinestiElf) &&
                (weapon.Type is > 21 and < 27 || weapon.Type == 19 || weapon.Type == 18))
            {
                plus++;
            }

            if (race == Race.Kender && weapon.Type == 67)
            {
                plus = (sbyte)(plus + 2);
            }

            thac0 = (byte)(thac0 + plus);
            return (thac0, profile with { Rolls = info.DamageRolls, Dice = info.DamageDice, Modifier = modifier });
        }
    }

    // charhlp.pas:407-438. Folds one readied item into the armor class adjustments.
    private static void AddItemArmorAdjust(
        BaseItem info,
        Item item,
        sbyte[] adjustments,
        ref bool magicBody,
        ref sbyte saveBonus)
    {
        unchecked
        {
            var points = info.ArmorBonus;
            if (points <= 0x7F)
            {
                return;
            }

            points &= 0x7F;
            var slot = info.Slot;
            if (slot == 1)
            {
                adjustments[1] = (sbyte)(points + item.Plus);
            }
            else if (points == 0)
            {
                if (slot == 9)
                {
                    if (item.Plus > adjustments[3])
                    {
                        adjustments[3] = item.Plus;
                    }
                }
                else
                {
                    adjustments[2] = (sbyte)(adjustments[2] + item.Plus);
                }

                saveBonus = (sbyte)(saveBonus + item.SaveBonus);
            }
            else if (points + item.Plus > adjustments[4])
            {
                adjustments[4] = (sbyte)(points + item.Plus);
                if (item.Plus > 0 && slot == 2)
                {
                    magicBody = true;
                }
            }
        }
    }
}
