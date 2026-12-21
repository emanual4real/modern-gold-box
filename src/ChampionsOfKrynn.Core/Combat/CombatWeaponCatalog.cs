using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;

namespace ChampionsOfKrynn.Core.Combat;

public sealed class CombatWeaponCatalog
{
    private readonly IReadOnlyDictionary<ItemTypeId, CombatWeaponProfile> profiles;
    private readonly CombatWeaponProfile unarmed;

    public CombatWeaponCatalog(
        IEnumerable<KeyValuePair<ItemTypeId, CombatWeaponProfile>> profiles,
        CombatWeaponProfile unarmed)
    {
        ArgumentNullException.ThrowIfNull(profiles);
        this.profiles = profiles.ToDictionary();
        this.unarmed = unarmed ?? throw new ArgumentNullException(nameof(unarmed));
        foreach (var profile in this.profiles.Values.Append(this.unarmed))
        {
            profile.Validate();
        }
    }

    public CombatWeaponProfile Resolve(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);
        var equipped = character.Runtime.Equipped[0];
        if (equipped is null ||
            !equipped.Equipped ||
            !character.Inventory.Contains(equipped))
        {
            equipped = character.Inventory.FirstOrDefault(item =>
                item.Equipped &&
                profiles.ContainsKey(item.Type));
        }

        if (equipped is not null && profiles.TryGetValue(equipped.Type, out var profile))
        {
            return profile with { Plus = equipped.Plus };
        }

        // cbtacts.pas:272-278 CalcWeaponDamage: with nothing readied the
        // source rolls the creature's own current phase-1 profile,
        // curRolls/curDice/curMod[1] (runtime index 0), which RecalcStats
        // copies from the unarmed fields and adds strength damage to
        // (charhlp.pas:714-731). A monster's natural attack keeps its dice.
        // cbtacts.pas:1335 IsBackstab: nothing readied allows a backstab.
        var backstabCapable = equipped is null;
        var rolls = character.Runtime.CurrentRolls[0];
        var dice = character.Runtime.CurrentDice[0];
        if (rolls > 0 && dice >= 2)
        {
            return new(
                unarmed.HalfAttackRate,
                rolls,
                dice,
                character.Runtime.CurrentModifiers[0],
                BackstabCapable: backstabCapable);
        }

        // PORT DEFECT: a current profile with no dice, or one-sided dice,
        // is not a valid CombatWeaponProfile; the source still rolls it
        // (cbtacts.pas:274-276: 0 dice give only curMod[1], a 1-sided die
        // gives 1 a roll). This catalog-wide profile is used instead.
        return unarmed with { BackstabCapable = backstabCapable };
    }

    public static CombatWeaponCatalog FromBaseItems(
        BaseItemCatalog baseItems,
        IEnumerable<ItemTypeId> weaponTypes,
        CombatWeaponProfile unarmed)
    {
        ArgumentNullException.ThrowIfNull(baseItems);
        ArgumentNullException.ThrowIfNull(weaponTypes);
        return new(
            weaponTypes.Select(type =>
                new KeyValuePair<ItemTypeId, CombatWeaponProfile>(
                    type,
                    CombatWeaponProfileFactory.Create(
                        type,
                        baseItems.Require(type)))),
            unarmed);
    }
}
