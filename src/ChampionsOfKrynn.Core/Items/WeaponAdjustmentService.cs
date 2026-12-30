using Krynn.Core.Characters;
using ModernGoldBox.Core.Items;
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
        sbyte racial = 0;
        if (character.Identity.Race is
                Race.SilvanestiElf or Race.QualinestiElf &&
            (weapon.Type.Value is 18 or 19 or
                >= 22 and <= 26))
        {
            racial = 1;
        }

        if (character.Identity.Race == Race.Kender &&
            weapon.Type.Value == 67)
        {
            racial = 2;
        }

        var user = new WeaponUser(
            character.Progression.BaseThac0,
            CharacterCombatAdjustments.DexterityMissile(character),
            CharacterCombatAdjustments.StrengthToHit(character),
            CharacterCombatAdjustments.StrengthDamage(character));
        var (thac0, modifier) = WeaponBonusRules.Apply(
            definition.Properties, definition.SmallDamageModifier, weapon.Plus, user,
            GetReadied(character, 11)?.Plus ?? 0, GetReadied(character, 12)?.Plus ?? 0, racial);

        character.Runtime.AdjustedThac0 = thac0;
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
