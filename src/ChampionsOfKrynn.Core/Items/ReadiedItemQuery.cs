using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Items;

public sealed class ReadiedItemQuery
{
    private readonly BaseItemCatalog baseItems;

    public ReadiedItemQuery(BaseItemCatalog baseItems)
    {
        this.baseItems = baseItems ??
            throw new ArgumentNullException(nameof(baseItems));
    }

    public BaseItemCatalog BaseItems => baseItems;

    public bool HasRangedWeapon(Character character) =>
        FindDefinition(GetReadied(character, 0), out var definition) &&
        definition.Range > 1;

    /// <summary>The readied primary weapon, equipped[0].</summary>
    public Item? GetReadiedWeapon(Character character) =>
        GetReadied(character, 0);

    public bool HasReadiedHoopak(Character character) =>
        GetReadied(character, 0)?.Type.Value == 67;

    public bool HasThrowableWeapon(Character character)
    {
        var weapon = GetReadied(character, 0);
        return weapon is not null &&
            HasRangedWeapon(character) &&
            (FindDefinition(weapon, out var definition) &&
                (definition.Properties & 0x14) == 0x14 ||
                weapon.Type.Value == 67);
    }

    public Item? FindDamagingRangedWeapon(Character character)
    {
        var weapon = GetReadied(character, 0);
        if (weapon is null)
        {
            return null;
        }

        var definition = baseItems.Require(weapon.Type);
        Item? damaging = null;
        if ((definition.Properties & 0x10) != 0)
        {
            damaging = weapon;
        }

        if ((definition.Properties & 0x08) != 0)
        {
            if ((definition.Properties & 0x01) != 0)
            {
                damaging = GetReadied(character, 11);
            }

            if ((definition.Properties & 0x80) != 0)
            {
                damaging = GetReadied(character, 12);
            }
        }

        return damaging;
    }

    public bool CanDamageAtRange(Character character)
    {
        var weapon = GetReadied(character, 0);
        return weapon is null
            ? false
            : FindDamagingRangedWeapon(character) is not null ||
                baseItems.Require(weapon.Type).Properties == 0x0A;
    }

    public Item? FindDamagingWeapon(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);
        var ranged = FindDamagingRangedWeapon(character);
        return ranged ?? GetReadied(character, 0);
    }

    private Item? GetReadied(Character character, byte slot)
    {
        ArgumentNullException.ThrowIfNull(character);
        var cached = character.Runtime.Equipped[slot];
        if (cached is not null &&
            cached.Equipped &&
            character.Inventory.Contains(cached))
        {
            return cached;
        }

        return character.Inventory.FirstOrDefault(item =>
            item.Equipped &&
            baseItems.Require(item.Type).Slot == slot);
    }

    private bool FindDefinition(
        Item? item,
        out BaseItemDefinition definition)
    {
        if (item is null)
        {
            definition = default!;
            return false;
        }

        definition = baseItems.Require(item.Type);
        return true;
    }
}
