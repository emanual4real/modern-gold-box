using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Combat;

public sealed class CombatAiEquipmentService
{
    private readonly BaseItemCatalog baseItems;
    private readonly EquipmentRecalculationService recalculation;
    private readonly EquipmentCommand equipment;
    private readonly CombatWeaponPriorityService priorities = new();

    public CombatAiEquipmentService(BaseItemCatalog baseItems)
    {
        this.baseItems =
            baseItems ?? throw new ArgumentNullException(nameof(baseItems));
        recalculation = new(baseItems);
        equipment = new(baseItems);
    }

    public CombatAiEquipmentResult Apply(
        CombatantState combatant,
        bool adjacentEnemy,
        bool targetIsUndead)
    {
        ArgumentNullException.ThrowIfNull(combatant);
        var character = combatant.Character;
        var currentWeapon = character.Runtime.Equipped[0];
        var currentShield = character.Runtime.Equipped[1];
        var handsWithoutCurrent =
            character.Runtime.HandsEquipped -
            Hands(currentWeapon) -
            Hands(currentShield);
        character.Runtime.HandsEquipped =
            unchecked((byte)Math.Max(0, handsWithoutCurrent));

        Item? bestRanged = null;
        Item? bestMelee = null;
        Item? bestShield = null;
        byte bestRangedPriority = 1;
        // combatai.pas:781-783 unarmed*[1]: Pascal phase 1 is runtime
        // index 0.
        var unarmedModifier =
            character.Runtime.UnarmedModifiers[0];
        var bestMeleePriority = unchecked((byte)(
            character.Runtime.UnarmedDice[0] *
            character.Runtime.UnarmedRolls[0] +
            (unarmedModifier > 0
                ? unarmedModifier * 2
                : 0)));
        byte bestShieldPriority = 0;

        foreach (var item in character.Inventory)
        {
            var definition = baseItems.Require(item.Type);
            if (definition.Slot == 0 &&
                (definition.ClassMask &
                 character.Runtime.ClassMask) != 0)
            {
                var priority = priorities.Calculate(
                    character,
                    item,
                    definition,
                    targetIsUndead);
                var ranged = (definition.Properties & 0x18) != 0;
                if (ranged &&
                    priority > bestRangedPriority)
                {
                    bestRanged = item;
                    bestRangedPriority = priority;
                }
                if ((definition.Properties & 0x08) == 0 &&
                    priority > bestMeleePriority)
                {
                    bestMelee = item;
                    bestMeleePriority = priority;
                }
            }

            if (definition.Slot == 1 &&
                (definition.ClassMask &
                 character.Runtime.ClassMask) > 0)
            {
                var priority = item.Plus >= 0
                    ? unchecked((byte)(item.Plus + 1))
                    : (byte)0;
                if (priority > bestShieldPriority)
                {
                    bestShield = item;
                    bestShieldPriority = priority;
                }
            }
        }

        var rangedAvailable = HasAmmunition(
            character,
            bestRanged);
        var genuineRanged = bestRanged is not null &&
            baseItems.Require(bestRanged.Type).Range > 1 &&
            (baseItems.Require(bestRanged.Type).Properties & 0x14) ==
                0x14;
        var selectedWeapon = bestRanged is not null &&
            bestRangedPriority > bestMeleePriority / 2 &&
            rangedAvailable &&
            (genuineRanged || !adjacentEnemy)
                ? bestRanged
                : bestMelee;
        // combatai.pas:851-896. Every ready and unready goes through
        // ToggleReadyItem, checked against the stored hands and slots
        // (EquipmentCommand storedState), so a special item's effect is
        // toggled and a refused ready (a non-kender's hoopak, hands full)
        // leaves the item off.
        // Unimplemented: ToggleReadyItem's refusal messages
        // (viewchar.pas:665-674); err 3 prints only for a player-controlled
        // creature in combat.
        var changed = false;
        var removals = new List<EffectRemovalResult>();
        // combatai.pas:852-855: no swap only when the readied weapon is the
        // pick or is cursed; with nothing readied the swap always runs.
        var weaponNeedsSwap =
            currentWeapon is null ||
            !(ReferenceEquals(currentWeapon, selectedWeapon) ||
              currentWeapon.Cursed);
        if (weaponNeedsSwap)
        {
            if (currentWeapon is not null)
            {
                Toggle(character, currentWeapon, removals);
            }
            // combatai.pas:860.
            recalculation.Recalculate(character);
            // combatai.pas:861-864: an uncursed shield's hands stop
            // counting, so a two-handed pick can be readied and the
            // shield is shed below.
            var heldShield = character.Runtime.Equipped[1];
            if (heldShield is not null && !heldShield.Cursed)
            {
                character.Runtime.HandsEquipped = unchecked((byte)(
                    character.Runtime.HandsEquipped - Hands(heldShield)));
            }
            if (selectedWeapon is not null)
            {
                Toggle(character, selectedWeapon, removals);
            }
            changed = true;
        }

        // combatai.pas:869. RecalcAttacksLeft (line 870) is the
        // coordinator's ConfigurePrimaryWeapon.
        recalculation.Recalculate(character);
        var equippedShield = character.Runtime.Equipped[1];
        var shieldNeedsSwap =
            equippedShield is null ||
            !(ReferenceEquals(equippedShield, bestShield) ||
              equippedShield.Cursed);
        if (character.Runtime.HandsEquipped > 2)
        {
            if (equippedShield is null || equippedShield.Cursed)
            {
                // combatai.pas:879 toggles the pick, not equipped[0]: when
                // a cursed weapon stayed readied, the pick is not readied
                // and the toggle tries to ready it, which the full hands
                // refuse.
                // SOURCE DEFECT (combatai.pas:879): with no pick the source
                // dereferences nil; C# cannot, so nothing is toggled.
                if (selectedWeapon is not null)
                {
                    Toggle(character, selectedWeapon, removals);
                }
            }
            else
            {
                Toggle(character, equippedShield, removals);
            }
            changed = true;
        }
        else if (character.Runtime.HandsEquipped < 2 &&
                 shieldNeedsSwap)
        {
            if (equippedShield is not null)
            {
                Toggle(character, equippedShield, removals);
            }
            // combatai.pas:888.
            recalculation.Recalculate(character);
            if (bestShield is not null)
            {
                Toggle(character, bestShield, removals);
            }
            changed = true;
        }

        // combatai.pas:893.
        recalculation.Recalculate(character);
        return new(
            character.Runtime.Equipped[0],
            character.Runtime.Equipped[1],
            changed,
            removals);
    }

    /// <summary>viewchar.pas:613-675 ToggleReadyItem.</summary>
    private void Toggle(
        Character character,
        Item item,
        List<EffectRemovalResult> removals)
    {
        var result = equipment.Toggle(character, item, storedState: true);
        // The coordinator hands removals with HandlerIncomplete to
        // CombatSession.ApplyItemRemovalOuterLayer (fxengine.pas:286-287).
        if (result.EffectRemoval is { HandlerIncomplete: true } removal)
        {
            removals.Add(removal);
        }
    }

    private int Hands(Item? item) =>
        item is null ? 0 : baseItems.Require(item.Type).Hands;

    private bool HasAmmunition(
        Character character,
        Item? weapon)
    {
        if (weapon is null)
        {
            return false;
        }

        var properties = baseItems.Require(weapon.Type).Properties;
        if ((properties & 0x10) != 0)
        {
            return true;
        }
        if ((properties & 0x08) != 0)
        {
            if ((properties & 0x01) != 0 &&
                character.Runtime.Equipped[11] is not null)
            {
                return true;
            }
            if ((properties & 0x80) != 0 &&
                character.Runtime.Equipped[12] is not null)
            {
                return true;
            }
        }

        return properties == 0x0a;
    }
}
