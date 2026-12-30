using ModernGoldBox.Core.Items;

namespace ModernGoldBox.Core.Combat;

/// <summary>An item as the computer's choice of weapon and shield reads it: its base-item record and its own fields.</summary>
public readonly record struct ArmingItem(
    byte Type,
    byte Slot,
    byte Hands,
    byte ClassMask,
    byte Flags,
    byte Range,
    byte RateOfFire,
    byte DamageRolls,
    byte DamageDice,
    sbyte DamageModifier,
    sbyte Plus,
    bool Cursed,
    byte Effect,
    byte Special)
{
    /// <summary>An item and its base-item record as the choice reads them.</summary>
    public static ArmingItem Of(BaseItemTable table, Item item)
    {
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(item);
        var info = table[item.Type];
        return new(
            item.Type, info.Slot, info.Hands, info.ClassMask, info.Flags, info.Range, info.RateOfFire, info.DamageRolls,
            info.DamageDice, info.SignedDamageModifier, item.Plus, item.Cursed, item.Effect, item.Special);
    }
}

/// <summary>What the choice reads of the creature: its classes, its alignment and its first unarmed attack.</summary>
public readonly record struct ArmingWielder(
    byte ClassMask,
    byte Alignment,
    byte UnarmedRolls,
    byte UnarmedDice,
    sbyte UnarmedModifier,
    byte HolyWaterType);

/// <summary>
/// The creature's live equipment and the rest of the game. The equipment state is the source's <c>equipped[]</c> and
/// <c>handsEquipped</c>, which the routine reads while <c>RecalcStats</c> and <c>ToggleReadyItem</c> change them, so the
/// implementation owns it.
/// </summary>
public interface IEquipmentServices<TItem>
    where TItem : class
{
    /// <summary>cr^.equipped[slot].</summary>
    TItem? Equipped(int slot);

    /// <summary>cr^.combat^.handsEquipped.</summary>
    byte HandsEquipped { get; set; }

    /// <summary>CharHlp.CountTargets(cr, 1): the enemies within one square.</summary>
    int CountAdjacentTargets();

    /// <summary>ViewChar.ToggleReadyItem(item). The source can pass nil (see the SOURCE DEFECT in the rule).</summary>
    void ToggleReadyItem(TItem? item);

    /// <summary>CharHlp.RecalcStats(cr).</summary>
    void RecalcStats();

    /// <summary>CbtActs.RecalcAttacksLeft(cr).</summary>
    void RecalcAttacksLeft();

    /// <summary>CharHlp.CombatPrintCreatureInfo(cr).</summary>
    void PrintCreatureInfo();
}

/// <summary>
/// The computer's choice of weapon and shield: combatai.pas, CalcWeaponPriority (CoK 712-743, DKK 583-601) and EquipWeaponAndArmor
/// (CoK 750-896, DKK 608-722); Pool of Radiance's OVL09.PAS, ScoreItem and UseBestItem, are the same rule.
/// </summary>
public static class WeaponAndArmorRules
{
    private const byte JavelinOfLightning = 83;
    private const byte AlignedWeapon = 0x84;
    private const byte WeaponSlot = 0;
    private const byte ShieldSlot = 1;
    private const int ArrowsSlot = 11;
    private const int QuarrelsSlot = 12;

    /// <summary>
    /// Scores a weapon: the product of its damage dice, 8 per plus, 2 per damage bonus, 2 per extra shot of a launcher
    /// and 3 when it takes at most one hand. Holy water scores 8 against an undead target. It scores 0 when it would need
    /// more than 3 hands, when it is aligned to another alignment, for the Javelin of Lightning, and when it is cursed.
    /// </summary>
    // The score is a Byte and the source's arithmetic has range checks off, so every step wraps at 256.
    public static byte WeaponScore(
        in ArmingItem item, byte handsEquipped, byte alignment, bool targetIsUndead, byte holyWaterType)
    {
        unchecked
        {
            var score = (byte)(item.DamageDice * item.DamageRolls);
            if (item.Plus > 0)
            {
                score = (byte)(score + item.Plus * 8);
            }

            if (item.DamageModifier > 0)
            {
                score = (byte)(score + item.DamageModifier * 2);
            }

            if (item.Type == holyWaterType && targetIsUndead)
            {
                score = 8;
            }

            if ((item.Flags & 0x08) != 0)
            {
                // The subtraction is made on integers, so a rate of 0 takes 2 away.
                score = (byte)(score + (item.RateOfFire - 1) * 2);
            }

            if (item.Hands <= 1)
            {
                score += 3;
            }

            if (item.Hands + handsEquipped > 3)
            {
                score = 0;
            }

            if (item.Special == AlignedWeapon && (item.Effect & 0x0F) != alignment)
            {
                score = 0;
            }

            if (item.Effect == JavelinOfLightning || item.Cursed)
            {
                score = 0;
            }

            return score;
        }
    }

    /// <summary>
    /// Re-equips a creature with its best usable weapon (its first unarmed damage sets the bar for melee) and its best
    /// shield (plus + 1). The ranged pick wins when it scores above half the melee score, has ammunition, and is a true
    /// ranged weapon or no enemy is beside the creature. Cursed items are never swapped out; with too many hands in use
    /// the shield, or else the weapon, is unreadied.
    /// </summary>
    /// <param name="items">The creature's items, in their order, as they stand before the routine runs.</param>
    /// <param name="targetIsUndead">The creature has a target and it is undead, which holy water is scored against.</param>
    // SOURCE DEFECT: (CoK combatai.pas:877-880, DKK 700-703) ToggleReadyItem(item) is called when too many hands are in
    // use and the shield is missing or cursed, and item is nil when no weapon was chosen. The source passes nil on; the
    // rule hands the services the null and leaves what that does to them, since C# cannot dereference it.
    public static void Equip<TItem>(
        in ArmingWielder wielder,
        IReadOnlyList<TItem> items,
        Func<TItem, ArmingItem> describe,
        bool targetIsUndead,
        IEquipmentServices<TItem> services)
        where TItem : class
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(describe);
        ArgumentNullException.ThrowIfNull(services);
        unchecked
        {
            // Take the hands of the weapon and the shield out of the count.
            if (services.Equipped(WeaponSlot) is { } worn0)
            {
                services.HandsEquipped = (byte)(services.HandsEquipped - describe(worn0).Hands);
            }

            if (services.Equipped(ShieldSlot) is { } worn1)
            {
                services.HandsEquipped = (byte)(services.HandsEquipped - describe(worn1).Hands);
            }

            TItem? bestWeapon = null;
            TItem? bestAlternative = null;
            TItem? bestShield = null;
            byte bestWeaponScore = 1;
            var bestAlternativeScore = (byte)(wielder.UnarmedDice * wielder.UnarmedRolls);
            if (wielder.UnarmedModifier > 0)
            {
                bestAlternativeScore = (byte)(bestAlternativeScore + wielder.UnarmedModifier * 2);
            }

            byte bestShieldScore = 0;
            var hands = services.HandsEquipped;
            foreach (var item in items)
            {
                var info = describe(item);
                if (info.Slot == WeaponSlot && (info.ClassMask & wielder.ClassMask) != 0)
                {
                    var score = WeaponScore(info, hands, wielder.Alignment, targetIsUndead, wielder.HolyWaterType);
                    if ((info.Flags & 0x18) != 0 && score > bestWeaponScore)
                    {
                        bestWeapon = item;
                        bestWeaponScore = score;
                    }

                    if ((info.Flags & 0x08) == 0 && score > bestAlternativeScore)
                    {
                        bestAlternative = item;
                        bestAlternativeScore = score;
                    }
                }

                if (info.Slot == ShieldSlot && (info.ClassMask & wielder.ClassMask) != 0)
                {
                    var score = info.Plus >= 0 ? (byte)(info.Plus + 1) : (byte)0;
                    if (score > bestShieldScore)
                    {
                        bestShield = item;
                        bestShieldScore = score;
                    }
                }
            }

            var specialWeapon = false;
            TItem? selected = null;
            byte flags = 0;
            if (bestWeapon is not null)
            {
                var info = describe(bestWeapon);
                specialWeapon = info.Range > 1 && (info.Flags & 0x14) == 0x14;
                flags = info.Flags;
                if ((flags & 0x10) != 0)
                {
                    selected = bestWeapon;
                }

                if ((flags & 0x08) != 0)
                {
                    // The quarrels' slot wins when a launcher takes both.
                    if ((flags & 0x01) != 0)
                    {
                        selected = services.Equipped(ArrowsSlot);
                    }

                    if ((flags & 0x80) != 0)
                    {
                        selected = services.Equipped(QuarrelsSlot);
                    }
                }
            }

            var selectionOk = selected is not null || flags == 0x0A;
            // The count is made only when everything before it holds ({$B-}), because it fills the target list.
            var choice = bestWeapon is not null && bestWeaponScore > bestAlternativeScore / 2 && selectionOk &&
                (specialWeapon || services.CountAdjacentTargets() == 0)
                ? bestWeapon
                : bestAlternative;

            var equipmentChanged = false;
            if (services.Equipped(WeaponSlot) is not { } weapon ||
                (!ReferenceEquals(weapon, choice) && !describe(weapon).Cursed))
            {
                if (services.Equipped(WeaponSlot) is { } unready)
                {
                    services.ToggleReadyItem(unready);
                }

                services.RecalcStats();
                // An uncursed shield's hands stop counting, so a two-handed pick can be readied and the shield is shed below.
                if (services.Equipped(ShieldSlot) is { } heldShield && !describe(heldShield).Cursed)
                {
                    services.HandsEquipped = (byte)(services.HandsEquipped - describe(heldShield).Hands);
                }

                if (choice is not null)
                {
                    services.ToggleReadyItem(choice);
                }

                equipmentChanged = true;
            }

            services.RecalcStats();
            services.RecalcAttacksLeft();
            var shieldNeedsSwap = services.Equipped(ShieldSlot) is not { } held ||
                (!ReferenceEquals(held, bestShield) && !describe(held).Cursed);

            if (services.HandsEquipped > 2)
            {
                // The pick is toggled, not equipped[0]: when a cursed weapon stayed readied, the toggle tries to ready
                // the pick, which the full hands refuse.
                if (services.Equipped(ShieldSlot) is { } shield && !describe(shield).Cursed)
                {
                    services.ToggleReadyItem(shield);
                }
                else
                {
                    services.ToggleReadyItem(choice);
                }

                equipmentChanged = true;
            }
            else if (services.HandsEquipped < 2 && shieldNeedsSwap)
            {
                if (services.Equipped(ShieldSlot) is { } unreadyShield)
                {
                    services.ToggleReadyItem(unreadyShield);
                }

                services.RecalcStats();
                if (bestShield is not null)
                {
                    services.ToggleReadyItem(bestShield);
                }

                equipmentChanged = true;
            }

            services.RecalcStats();
            if (equipmentChanged)
            {
                services.PrintCreatureInfo();
            }
        }
    }
}
