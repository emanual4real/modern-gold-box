using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Items;

public sealed class WeaponAdjustmentService
{
    private readonly BaseItemCatalog baseItems;

    public WeaponAdjustmentService(BaseItemCatalog baseItems)
    {
        this.baseItems = baseItems ??
            throw new ArgumentNullException(nameof(baseItems));
    }

    public bool Adjust(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);
        var weapon = GetReadied(character, 0);
        if (weapon is null)
        {
            return false;
        }

        var definition = baseItems.Require(weapon.Type);
        var thac0 = character.Progression.BaseThac0;
        if ((definition.Properties & 0x02) != 0)
        {
            thac0 = checked((byte)(thac0 +
                CharacterCombatAdjustments.DexterityMissile(character)));
        }

        var modifier = definition.SmallDamageModifier;
        if ((definition.Properties & 0x04) != 0)
        {
            thac0 = checked((byte)(thac0 +
                CharacterCombatAdjustments.StrengthToHit(character)));
            modifier = checked((sbyte)(modifier +
                CharacterCombatAdjustments.StrengthDamage(character)));
        }

        var magicBonus = weapon.Plus;
        if ((definition.Properties & 0x80) != 0)
        {
            magicBonus = checked((sbyte)(magicBonus +
                (GetReadied(character, 12)?.Plus ?? 0)));
        }

        if ((definition.Properties & 0x01) != 0)
        {
            magicBonus = checked((sbyte)(magicBonus +
                (GetReadied(character, 11)?.Plus ?? 0)));
        }

        modifier = checked((sbyte)(modifier + magicBonus));
        if (character.Identity.Race is
                Race.SilvanestiElf or Race.QualinestiElf &&
            (weapon.Type.Value is 18 or 19 or
                >= 22 and <= 26))
        {
            magicBonus++;
        }

        if (character.Identity.Race == Race.Kender &&
            weapon.Type.Value == 67)
        {
            magicBonus = checked((sbyte)(magicBonus + 2));
        }

        character.Runtime.AdjustedThac0 = checked(
            (byte)(thac0 + magicBonus));
        // charhlp.pas:348-371 curMod/curRolls/curDice[1]: Pascal phase 1
        // is runtime index 0.
        character.Runtime.SetCurrentProfile(
            0,
            character.Runtime.CurrentAttacks[0],
            definition.SmallDamageRolls,
            definition.SmallDamageDice,
            modifier);
        return true;
    }

    private Item? GetReadied(Character character, byte slot) =>
        character.Runtime.Equipped[slot] ??
        character.Inventory.FirstOrDefault(item =>
            item.Equipped &&
            baseItems.Require(item.Type).Slot == slot);
}
