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
        var equipped = character.Inventory.FirstOrDefault(item => item.Equipped);
        return equipped is not null && profiles.TryGetValue(equipped.Type, out var profile)
            ? profile
            : unarmed;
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
