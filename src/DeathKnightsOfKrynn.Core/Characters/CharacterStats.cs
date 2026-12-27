using ModernGoldBox.Core.Items;
using ModernGoldBox.Core.Combat;
using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;
using DeathKnightsOfKrynn.Core.Items;

namespace DeathKnightsOfKrynn.Core.Characters;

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
    public static sbyte DexterityArmorAdjustment(byte dexterity) => DexterityRules.ArmorAdjustment(dexterity);

    /// <summary>charhlp.pas:888-904. Zero unless the character takes Strength bonuses.</summary>
    public static sbyte StrToHitAdjust(DeathKnightsCharacter character)
    {
        ArgumentNullException.ThrowIfNull(character);
        return character.Combat.UsesStrength ? StrengthRules.ToHitAdjustment(CharacterMovement.TranslatedStrength(character)) : (sbyte)0;
    }

    /// <summary>charhlp.pas:906-924. Zero unless the character takes Strength bonuses.</summary>
    public static sbyte StrDamageAdjust(DeathKnightsCharacter character)
    {
        ArgumentNullException.ThrowIfNull(character);
        return character.Combat.UsesStrength ? StrengthRules.DamageAdjustment(CharacterMovement.TranslatedStrength(character)) : (sbyte)0;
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
    /// <returns>GDVars.equippedWeight, a Word. The character is changed in place.</returns>
    public static ushort Recalculate(DeathKnightsCharacter character, BaseItemTable table, byte partyMoveModifier)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(table);
        unchecked
        {
            var slots = DeathKnightsSlots.Of(character, table);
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
                current[index] = current[index].With(_w => {
                    _w.Rolls = combat.Unarmed[index].Rolls;
                    _w.Dice = combat.Unarmed[index].Dice;
                    _w.Modifier = combat.Unarmed[index].Modifier;
                 });
            }

            var armor = new ArmorClassBonuses(DexterityArmorAdjustment(character.Abilities[(int)AbilityIndex.Dexterity].Current));
            var thac0 = combat.BaseThac0;
            var weapon = slots[0];
            if (weapon is null)
            {
                thac0 = (byte)(StrToHitAdjust(character) + thac0);
                current[0] = current[0].With(_w => { _w.Modifier = (sbyte)(StrDamageAdjust(character) + current[0].Modifier); });
            }
            else
            {
                (thac0, current[0]) = WeaponAdjust(character, table, slots, weapon, current[0]);
            }

            foreach (var item in character.Items.Where(item => item.Equipped))
            {
                // charhlp.pas:407-438.
                var info = table[item.Type];
                armor.Add(info.Slot, info.ArmorBonus, item.Plus, item.SaveBonus);
            }

            // The character holds armor class as it is shown, 60 minus the byte the source stores (charhlp.pas:616-625).
            var (front, rear) = armor.Totals((byte)(ArmorClassOffset - combat.BaseArmorClass));
            character.Encumbrance = encumbrance;
            character.ItemCount = (byte)character.Items.Count;
            character.Combat = combat.With(_w => {
                _w.HandsEquipped = slots.HandsEquipped;
                _w.Current = current;
                _w.SaveBonus = armor.SaveBonus;
                _w.FrontArmorClass = ArmorClassOffset - front;
                _w.RearArmorClass = ArmorClassOffset - rear;
                _w.AdjustedThac0 = thac0;
             });
            var rate = CharacterMovement.Recalculate(character, table, partyMoveModifier);
            character.Combat.CurrentMovement = (byte)(rate / 2);
            return equippedWeight;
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
        var info = table[weapon.Type];
        var race = character.Identity.Race;
        sbyte racial = 0;
        if ((race is Race.SilvanestiElf or Race.QualinestiElf) &&
            (weapon.Type is > 21 and < 27 || weapon.Type == 19 || weapon.Type == 18))
        {
            racial = 1;
        }

        if (race == Race.Kender && weapon.Type == 67)
        {
            racial = 2;
        }

        var user = new WeaponUser(
            character.Combat.BaseThac0,
            DexterityRules.MissileAdjustment(character.Abilities[(int)AbilityIndex.Dexterity].Current),
            StrToHitAdjust(character),
            StrDamageAdjust(character));
        var (thac0, modifier) = WeaponBonusRules.Apply(
            info.Flags, info.SignedDamageModifier, weapon.Plus, user,
            slots[ArrowsSlot]?.Plus ?? 0, slots[QuarrelsSlot]?.Plus ?? 0, racial);
        return (thac0, profile.With(_w => { _w.Rolls = info.DamageRolls; _w.Dice = info.DamageDice; _w.Modifier = modifier; }));
    }
}
