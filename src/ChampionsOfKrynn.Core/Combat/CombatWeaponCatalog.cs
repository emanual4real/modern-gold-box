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

        // PORT DEFECT: with nothing readied the source rolls the creature's
        // own current profile (cbtacts.pas:272-278 CalcWeaponDamage,
        // curRolls/curDice/curMod copied from the unarmed fields by
        // RecalcStats), so a monster's natural attack keeps its dice; this
        // one catalog-wide profile replaces it for every creature, in
        // ordinary attacks and sweeps alike.
        return unarmed;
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
