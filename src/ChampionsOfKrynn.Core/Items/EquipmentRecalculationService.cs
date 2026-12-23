using Krynn.Core.Characters;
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
        var armor = new ArmorAdjustments();
        character.Runtime.SaveBonus = 0;
        character.Runtime.CurrentMovement =
            character.Progression.MovementBase;
        character.Runtime.AdjustedThac0 =
            character.Progression.BaseThac0;
        armor.SetDexterity(
            CharacterCombatAdjustments.DexterityArmor(character));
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
            armor.Add(character.Runtime, item, definition);
        }

        if (armor.IsMagicBody)
        {
            armor.ClearRing();
        }

        movement.AdjustEncumbrance(character);
        var bestArmor = Math.Max(
            (int)armor.Values[4],
            ArmorClassOffset - character.Progression.BaseArmorClass);
        var storedFrontArmorClass = armor.Values[0] +
            armor.Values[1] +
            armor.Values[2] +
            armor.Values[3] +
            bestArmor;
        var storedRearArmorClass = bestArmor +
            armor.Values[2] +
            armor.Values[3] -
            2;
        character.Runtime.FrontArmorClass =
            ArmorClassOffset - storedFrontArmorClass;
        character.Runtime.RearArmorClass =
            ArmorClassOffset - storedRearArmorClass;
        character.Runtime.AttackLevel = CalculateAttackLevel(character);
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

    private static byte CalculateAttackLevel(Character character)
    {
        if (character.Identity.Race >= Race.Monster)
        {
            return 1;
        }

        var fighter = character.Progression.ClassLevels[2];
        var knight = character.Progression.ClassLevels[7];
        var ranger = character.Progression.ClassLevels[4];
        // PORT DEFECT (user decision 2026-12-23): the source also counts the earlier class levels (classLevels2, dualClassThreshold); no CoK code sets them, so only the plain class level counts.
        if (fighter <= 0 && knight <= 0 && ranger <= 0)
        {
            return 1;
        }

        return (byte)Math.Max(
            fighter,
            Math.Max(knight, ranger));
    }
}
