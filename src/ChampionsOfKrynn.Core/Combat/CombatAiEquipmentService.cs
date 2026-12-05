using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;

namespace ChampionsOfKrynn.Core.Combat;

public sealed class CombatAiEquipmentService
{
    private readonly BaseItemCatalog baseItems;
    private readonly EquipmentRecalculationService recalculation;
    private readonly CombatWeaponPriorityService priorities = new();

    public CombatAiEquipmentService(BaseItemCatalog baseItems)
    {
        this.baseItems =
            baseItems ?? throw new ArgumentNullException(nameof(baseItems));
        recalculation = new(baseItems);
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
        var unarmedModifier =
            character.Runtime.UnarmedModifiers[1];
        var bestMeleePriority = unchecked((byte)(
            character.Runtime.UnarmedDice[1] *
            character.Runtime.UnarmedRolls[1] +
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
        var changed = false;
        var weaponNeedsSwap =
            currentWeapon?.Cursed != true &&
            !ReferenceEquals(currentWeapon, selectedWeapon);
        if (weaponNeedsSwap)
        {
            if (currentWeapon is not null)
            {
                currentWeapon.Equipped = false;
            }
            if (selectedWeapon is not null)
            {
                selectedWeapon.Equipped = true;
            }
            changed = true;
        }

        recalculation.Recalculate(character);
        var weapon = character.Runtime.Equipped[0];
        var shieldNeedsSwap =
            character.Runtime.Equipped[1]?.Cursed != true &&
            !ReferenceEquals(
                character.Runtime.Equipped[1],
                bestShield);
        if (character.Runtime.HandsEquipped > 2)
        {
            var equippedShield = character.Runtime.Equipped[1];
            if (equippedShield is not null &&
                !equippedShield.Cursed)
            {
                equippedShield.Equipped = false;
            }
            else if (weapon is not null)
            {
                weapon.Equipped = false;
            }
            changed = true;
        }
        else if (character.Runtime.HandsEquipped < 2 &&
                 shieldNeedsSwap)
        {
            var equippedShield = character.Runtime.Equipped[1];
            if (equippedShield is not null)
            {
                equippedShield.Equipped = false;
            }
            if (bestShield is not null)
            {
                bestShield.Equipped = true;
            }
            changed = true;
        }

        recalculation.Recalculate(character);
        return new(
            character.Runtime.Equipped[0],
            character.Runtime.Equipped[1],
            changed);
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
