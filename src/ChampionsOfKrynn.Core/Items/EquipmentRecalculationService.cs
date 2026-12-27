using Krynn.Core.Characters;
using ModernGoldBox.Core.Items;
using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Items;

public sealed class EquipmentRecalculationService
{
    private const int ArmorClassOffset = 60;
    private readonly BaseItemCatalog baseItems;
    private readonly CharacterInventoryCalculator inventory;
    private readonly WeaponAdjustmentService weapons;
    private readonly MovementAdjustmentService movement;

    public EquipmentRecalculationService(BaseItemCatalog baseItems)
    {
        this.baseItems = baseItems ??
            throw new ArgumentNullException(nameof(baseItems));
        inventory = new(baseItems);
        weapons = new(baseItems);
        movement = new(baseItems);
    }

    public ushort Recalculate(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);
        var equippedWeight = inventory.Recalculate(character);
        var armor = new ArmorClassBonuses(CharacterCombatAdjustments.DexterityArmor(character));
        character.Runtime.CurrentMovement =
            character.Progression.MovementBase;
        character.Runtime.AdjustedThac0 =
            character.Progression.BaseThac0;
        CopyUnarmed(character, 0);
        CopyUnarmed(character, 1);

        if (!weapons.Adjust(character))
        {
            character.Runtime.AdjustedThac0 = checked((byte)(
                (character.Runtime.AdjustedThac0 ??
                    character.Progression.BaseThac0) +
                CharacterCombatAdjustments.StrengthToHit(character)));
            // charhlp.pas:727-731 curMod[1]: Pascal phase 1 is runtime
            // index 0.
            character.Runtime.SetCurrentProfile(
                0,
                character.Runtime.CurrentAttacks[0],
                character.Runtime.CurrentRolls[0],
                character.Runtime.CurrentDice[0],
                checked((sbyte)(
                    character.Runtime.CurrentModifiers[0] +
                    CharacterCombatAdjustments.StrengthDamage(character))));
        }

        foreach (var item in character.Inventory.Where(item =>
            item.Equipped))
        {
            var definition = baseItems.Require(item.Type);
            movement.AdjustArmor(character, item);
            // charhlp.pas:402-433.
            armor.Add(definition.Slot, definition.ArmorDescription, item.Plus, item.SaveBonus);
        }

        movement.AdjustEncumbrance(character);
        var (front, rear) = armor.Totals(
            unchecked((byte)(ArmorClassOffset - character.Progression.BaseArmorClass)));
        character.Runtime.SaveBonus = armor.SaveBonus;
        character.Runtime.FrontArmorClass = ArmorClassOffset - front;
        character.Runtime.RearArmorClass = ArmorClassOffset - rear;
        character.Runtime.AttackLevel = Krynn.Core.Combat.AttackLevelRules.Calculate(
            character.Progression.ClassLevels,
            character.Identity.Race);
        return equippedWeight;
    }

    private static void CopyUnarmed(Character character, int index)
    {
        character.Runtime.SetCurrentProfile(
            index,
            character.Runtime.CurrentAttacks[index],
            character.Runtime.UnarmedRolls[index],
            character.Runtime.UnarmedDice[index],
            character.Runtime.UnarmedModifiers[index]);
    }
}
