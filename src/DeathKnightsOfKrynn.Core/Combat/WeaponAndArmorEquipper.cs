using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Items;

namespace DeathKnightsOfKrynn.Core.Combat;

/// <summary>
/// What <see cref="WeaponAndArmorEquipper"/> needs from a creature's live equipment and the rest of the game. The
/// equipment state is the source's <c>equipped[]</c> and <c>handsEquipped</c>, which the routine reads while
/// <c>RecalcStats</c> and <c>ToggleReadyItem</c> change them, so the implementation owns it.
/// </summary>
// Unimplemented: every member. ViewChar.ToggleReadyItem (readying or unreadying an item), CharHlp.RecalcStats (which
// refreshes equipped[] and handsEquipped; DKK charhlp.pas:709-745), CharHlp.CountTargets (charhlp.pas:1386-1412),
// CbtActs.RecalcAttacksLeft (ported as AttackRates) and CharHlp.CombatPrintCreatureInfo.
public interface IEquipmentServices
{
    /// <summary>cr^.equipped[slot].</summary>
    Item? Equipped(int slot);

    /// <summary>cr^.combat^.handsEquipped.</summary>
    byte HandsEquipped { get; set; }

    /// <summary>CharHlp.CountTargets(cr, 1, False): the enemies within one square.</summary>
    int CountAdjacentTargets();

    /// <summary>ViewChar.ToggleReadyItem(item). The source can pass nil (see the SOURCE DEFECT in the equipper).</summary>
    void ToggleReadyItem(Item? item);

    /// <summary>CharHlp.RecalcStats(cr).</summary>
    void RecalcStats();

    /// <summary>CbtActs.RecalcAttacksLeft(cr).</summary>
    void RecalcAttacksLeft();

    /// <summary>CharHlp.CombatPrintCreatureInfo(cr).</summary>
    void PrintCreatureInfo();
}

/// <summary>combatai.pas (DKK): EquipWeaponAndArmor, lines 608-722.</summary>
public static class WeaponAndArmorEquipper
{
    private const byte WeaponSlot = 0;
    private const byte ShieldSlot = 1;
    private const int ArrowsSlot = 11;
    private const int QuarrelsSlot = 12;

    /// <summary>
    /// Re-equips a creature with its best usable weapon (<see cref="WeaponPriority"/>; its first unarmed damage sets the
    /// bar for melee) and its best shield (plus + 1). The ranged pick wins when it scores above half the melee score,
    /// has ammunition, and is a true ranged weapon or no enemy is beside the creature. Cursed items are never swapped
    /// out; with too many hands in use the shield, or else the weapon, is unreadied.
    /// </summary>
    /// <param name="creature">The creature's character as it stands before the routine runs.</param>
    /// <param name="target">The creature's target, which holy water is scored against; or null.</param>
    // SOURCE DEFECT: combatai.pas:700-703 calls ToggleReadyItem(item) when too many hands are in use and the shield is
    // missing or cursed, and item is nil when no weapon was chosen. The source passes nil on; the port hands the
    // services the null and leaves what that does to them, since C# cannot dereference it.
    // PORT DEFECT: the items are read once, at the start, as the source reads them before any item is toggled.
    public static void Equip(
        DeathKnightsCharacter character,
        BaseItemTable table,
        DeathKnightsCharacter? target,
        IEquipmentServices services)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(services);
        unchecked
        {
            // Take the hands of the weapon and the shield out of the count (combatai.pas:628-631).
            if (services.Equipped(WeaponSlot) is { } worn0)
            {
                services.HandsEquipped = (byte)(services.HandsEquipped - table[worn0.Type].Hands);
            }

            if (services.Equipped(ShieldSlot) is { } worn1)
            {
                services.HandsEquipped = (byte)(services.HandsEquipped - table[worn1.Type].Hands);
            }

            Item? bestWeapon = null;
            Item? bestAlternative = null;
            Item? bestShield = null;
            byte bestWeaponScore = 1;
            var unarmed = character.Combat.Unarmed[0];
            var bestAlternativeScore = (byte)(unarmed.Dice * unarmed.Rolls);
            if (unarmed.Modifier > 0)
            {
                bestAlternativeScore = (byte)(bestAlternativeScore + unarmed.Modifier * 2);
            }

            byte bestShieldScore = 0;
            var classMask = character.Combat.ClassMask;
            // WeaponPriority reads the wielder's hands, which the routine has just changed.
            var wielder = character.Clone();
            wielder.Combat = wielder.Combat.With(_w => { _w.HandsEquipped = services.HandsEquipped; });
            foreach (var item in character.Items)
            {
                var info = table[item.Type];
                if (info.Slot == 0 && (info.ClassMask & classMask) != 0)
                {
                    var score = WeaponPriority.Calculate(table, wielder, item, target);
                    if (((info.Flags & 0x08) != 0 || (info.Flags & 0x10) != 0) && score > bestWeaponScore)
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

                if (info.Slot == 1 && (info.ClassMask & classMask) > 0)
                {
                    var score = item.Plus >= 0 ? (byte)(item.Plus + 1) : (byte)0;
                    if (score > bestShieldScore)
                    {
                        bestShield = item;
                        bestShieldScore = score;
                    }
                }
            }

            var specialWeapon = bestWeapon is not null &&
                table[bestWeapon.Type].Range > 1 &&
                (table[bestWeapon.Type].Flags & 0x14) == 0x14;
            Item? selected = null;
            byte flags = 0;
            if (bestWeapon is not null)
            {
                flags = table[bestWeapon.Type].Flags;
                if ((flags & 0x10) != 0)
                {
                    selected = bestWeapon;
                }

                if ((flags & 0x08) != 0)
                {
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
            var item0 = bestWeapon is not null && bestWeaponScore > bestAlternativeScore / 2 && selectionOk &&
                (specialWeapon || services.CountAdjacentTargets() == 0)
                ? bestWeapon
                : bestAlternative;

            var equipmentChanged = false;
            var validCurrent = true;
            if (services.Equipped(WeaponSlot) is { } weapon &&
                (ReferenceEquals(weapon, item0) || weapon.Cursed))
            {
                validCurrent = false;
            }

            if (validCurrent)
            {
                if (services.Equipped(WeaponSlot) is { } unready)
                {
                    services.ToggleReadyItem(unready);
                }

                services.RecalcStats();
                if (services.Equipped(ShieldSlot) is { Cursed: false } shield)
                {
                    services.HandsEquipped = (byte)(services.HandsEquipped - table[shield.Type].Hands);
                }

                if (item0 is not null)
                {
                    services.ToggleReadyItem(item0);
                }

                equipmentChanged = true;
            }

            services.RecalcStats();
            services.RecalcAttacksLeft();
            validCurrent = true;
            if (services.Equipped(ShieldSlot) is { } held &&
                (ReferenceEquals(held, bestShield) || held.Cursed))
            {
                validCurrent = false;
            }

            if (services.HandsEquipped > 2)
            {
                if (services.Equipped(ShieldSlot) is not { Cursed: false } shield)
                {
                    services.ToggleReadyItem(item0);
                }
                else
                {
                    services.ToggleReadyItem(shield);
                }

                equipmentChanged = true;
            }
            else if (services.HandsEquipped < 2 && validCurrent)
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
