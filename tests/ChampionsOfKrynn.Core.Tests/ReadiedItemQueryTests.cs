using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class ReadiedItemQueryTests
{
    [Fact]
    public void DetectsRangedThrownAndHoopakWeapon()
    {
        var character = CreateCharacter();
        var query = CreateQuery(
            (67, Definition(slot: 0, range: 4, properties: 0x14)));
        character.AddItem(CreateItem(67));

        Assert.True(query.HasRangedWeapon(character));
        Assert.True(query.HasThrowableWeapon(character));
        Assert.True(query.HasReadiedHoopak(character));
    }

    [Fact]
    public void RangedRequiresReadiedSlotZeroAndRangeAboveOne()
    {
        var character = CreateCharacter();
        var query = CreateQuery(
            (1, Definition(slot: 0, range: 1, properties: 0x14)));
        character.AddItem(CreateItem(1));

        Assert.False(query.HasRangedWeapon(character));
        Assert.False(query.HasThrowableWeapon(character));
    }

    [Fact]
    public void FindsThrownWeaponOrArrowAndQuarrelAmmo()
    {
        var thrown = CreateCharacter();
        thrown.AddItem(CreateItem(1));
        var arrowBow = CreateCharacter();
        var arrows = CreateItem(2);
        arrowBow.AddItem(CreateItem(3));
        arrowBow.AddItem(arrows);
        var crossbow = CreateCharacter();
        var quarrels = CreateItem(4);
        crossbow.AddItem(CreateItem(5));
        crossbow.AddItem(quarrels);
        var query = CreateQuery(
            (1, Definition(slot: 0, range: 4, properties: 0x10)),
            (2, Definition(slot: 11, range: 0, properties: 0)),
            (3, Definition(slot: 0, range: 4, properties: 0x09)),
            (4, Definition(slot: 12, range: 0, properties: 0)),
            (5, Definition(slot: 0, range: 4, properties: 0x88)));

        Assert.Same(
            thrown.Inventory[0],
            query.FindDamagingRangedWeapon(thrown));
        Assert.Same(arrows, query.FindDamagingRangedWeapon(arrowBow));
        Assert.Same(quarrels, query.FindDamagingRangedWeapon(crossbow));
    }

    [Fact]
    public void ExactProperties0ACanDamageWithoutItem()
    {
        var character = CreateCharacter();
        character.AddItem(CreateItem(1));
        var query = CreateQuery(
            (1, Definition(slot: 0, range: 4, properties: 0x0A)));

        Assert.Null(query.FindDamagingRangedWeapon(character));
        Assert.True(query.CanDamageAtRange(character));
    }

    [Fact]
    public void FindDamagingWeaponFallsBackToReadiedMeleeSlot()
    {
        var character = CreateCharacter();
        var weapon = CreateItem(1);
        character.AddItem(weapon);
        var query = CreateQuery(
            (1, Definition(slot: 0, range: 1, properties: 0x00)));

        Assert.Same(weapon, query.FindDamagingWeapon(character));
        Assert.Null(query.FindDamagingRangedWeapon(character));
    }

    [Fact]
    public void FindDamagingWeaponPrefersRangedOrThrownWeapon()
    {
        var character = CreateCharacter();
        var thrown = CreateItem(2);
        character.AddItem(thrown);
        var query = CreateQuery(
            (2, Definition(slot: 0, range: 4, properties: 0x10)));

        Assert.Same(thrown, query.FindDamagingWeapon(character));
    }

    [Fact]
    public void MissingAmmoCannotDamageAtRange()
    {
        var character = CreateCharacter();
        character.AddItem(CreateItem(1));
        var query = CreateQuery(
            (1, Definition(slot: 0, range: 4, properties: 0x09)));

        Assert.Null(query.FindDamagingRangedWeapon(character));
        Assert.False(query.CanDamageAtRange(character));
    }

    private static ReadiedItemQuery CreateQuery(
        params (byte Type, BaseItemDefinition Definition)[] rows) =>
        new(new(rows.Select(row =>
            new KeyValuePair<ItemTypeId, BaseItemDefinition>(
                new(row.Type),
                row.Definition))));

    private static BaseItemDefinition Definition(
        byte slot,
        byte range,
        byte properties) =>
        new(
            slot,
            0,
            0, 0, 0, 0, 0, 0,
            0, 0, 0, 0,
            range,
            0,
            properties);

    private static Character CreateCharacter() =>
        new(
            new(
                new(1),
                "Ranger",
                Race.Human,
                CharacterClass.Fighter,
                0,
                0),
            new(),
            new());

    private static Item CreateItem(byte type) =>
        new(
            new(type),
            $"Item {type}",
            new(type),
            new StandardItemData(0, 0, 0))
        {
            Equipped = true,
        };
}
