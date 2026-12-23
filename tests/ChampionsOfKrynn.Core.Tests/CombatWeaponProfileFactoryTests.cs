using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CombatWeaponProfileFactoryTests
{
    [Fact]
    public void MapsSmallAndLargeDamageAndRangedProperties()
    {
        var definition = new BaseItemDefinition(
            Slot: 0,
            Hands: 2,
            LargeDamageRolls: 2,
            LargeDamageDice: 8,
            LargeDamageModifier: 2,
            RateOfFire: 3,
            ArmorDescription: 0,
            DefenseFlags: 0,
            WeaponFlag: 0,
            SmallDamageRolls: 1,
            SmallDamageDice: 4,
            SmallDamageModifier: 1,
            Range: 12,
            ClassMask: 0x08,
            Properties: 0x08);

        var profile = CombatWeaponProfileFactory.Create(
            new(3),
            definition);

        Assert.Equal(3, profile.HalfAttackRate);
        Assert.Equal(1, profile.DamageDice);
        Assert.Equal(4, profile.DamageSides);
        Assert.Equal(1, profile.DamageModifier);
        Assert.Equal(2, profile.LargeDamageDice);
        Assert.Equal(8, profile.LargeDamageSides);
        Assert.Equal(2, profile.LargeDamageModifier);
        Assert.True(profile.Ranged);
        Assert.True(profile.ConsumesAmmunition);
        Assert.True(profile.BackstabCapable);
        Assert.Equal(
            new ItemTypeId(3),
            profile.ItemType);
    }

    [Fact]
    public void UsesSourceBackstabCapableItemIdsOnly()
    {
        var definition = WeaponDefinition();

        // cbtacts.pas:1335-1336.
        Assert.False(
            CombatWeaponProfileFactory.Create(
                new(2),
                definition).BackstabCapable);
        Assert.True(
            CombatWeaponProfileFactory.Create(
                new(67),
                definition).BackstabCapable);
        Assert.True(
            CombatWeaponProfileFactory.Create(
                new(18),
                definition).BackstabCapable);
        Assert.False(
            CombatWeaponProfileFactory.Create(
                new(20),
                definition).BackstabCapable);
    }

    // charhlp.pas:1649-1657 FindDamagingRangedWeapon: properties exactly
    // $0A (the sling) fire with no ammunition item; any other $08 weapon
    // draws ammunition.
    [Theory]
    [InlineData(0x0A, false)]
    [InlineData(0x0B, true)]
    [InlineData(0x08, true)]
    [InlineData(0x18, true)]
    public void SlingPropertiesNeedNoAmmunition(byte properties, bool consumes)
    {
        var profile = CombatWeaponProfileFactory.Create(
            new(28),
            WeaponDefinition() with { Properties = properties, Range = 21 });

        Assert.True(profile.Ranged);
        Assert.Equal(consumes, profile.ConsumesAmmunition);
    }

    [Fact]
    public void DetectsThrowableWeaponsFromSourcePropertiesAndHoopakId()
    {
        var thrownWeapon = CombatWeaponProfileFactory.Create(
            new(3),
            WeaponDefinition() with { Properties = 0x14, Range = 6 });
        var nonThrowable = CombatWeaponProfileFactory.Create(
            new(3),
            WeaponDefinition() with { Properties = 0x18, Range = 6 });
        var hoopak = CombatWeaponProfileFactory.Create(
            KnownItemTypes.Hoopak,
            WeaponDefinition() with { Range = 6 });

        Assert.True(thrownWeapon.Throwable);
        Assert.False(nonThrowable.Throwable);
        Assert.True(hoopak.Throwable);
    }

    [Fact]
    public void RejectsNonWeaponAndZeroDamageRows()
    {
        Assert.Throws<ArgumentException>(
            () => CombatWeaponProfileFactory.Create(
                new(2),
                WeaponDefinition() with { Slot = 2 }));
        Assert.Throws<InvalidOperationException>(
            () => CombatWeaponProfileFactory.Create(
                new(2),
                WeaponDefinition() with { SmallDamageRolls = 0 }));
    }

    [Fact]
    public void BuildsCombatCatalogFromSelectedBaseItemIds()
    {
        var baseItems = new BaseItemCatalog(
        [
            new(new(3), WeaponDefinition()),
            new(new(17), WeaponDefinition() with
            {
                SmallDamageRolls = 2,
            }),
        ]);
        var catalog = CombatWeaponCatalog.FromBaseItems(
            baseItems,
            [new(3), new(17)],
            new(2, 1, 3));
        var character = new Character(
            new(
                new(1),
                "Fighter",
                Race.Human,
                CharacterClass.Fighter,
                0,
                0),
            new(),
            new());
        character.AddItem(new(
            new(1),
            "Blade",
            new(17),
            new StandardItemData(0, 0, 0))
        {
            Equipped = true,
        });

        var profile = catalog.Resolve(character);

        Assert.Equal(2, profile.DamageDice);
        Assert.True(profile.BackstabCapable);
    }

    [Fact]
    public void ResolvesReadiedWeaponInsteadOfEarlierEquippedItem()
    {
        var baseItems = new BaseItemCatalog(
        [
            new(new(3), WeaponDefinition()),
            new(new(17), WeaponDefinition() with
            {
                SmallDamageRolls = 2,
            }),
        ]);
        var catalog = CombatWeaponCatalog.FromBaseItems(
            baseItems,
            [new(3), new(17)],
            new(2, 1, 3));
        var character = new Character(
            new(
                new(1),
                "Fighter",
                Race.Human,
                CharacterClass.Fighter,
                0,
                0),
            new(),
            new());
        var earlierEquippedItem = new Item(
            new(1),
            "Synthetic armor",
            new(99),
            new StandardItemData(0, 0, 0))
        {
            Equipped = true,
        };
        var weapon = new Item(
            new(2),
            "Blade",
            new(17),
            new StandardItemData(0, 0, 0))
        {
            Equipped = true,
        };
        character.AddItem(earlierEquippedItem);
        character.AddItem(weapon);
        character.Runtime.SetEquipped(0, weapon);

        // charhlp.pas:342 and cbtacts.pas:807-810 read the weapon from equipped[0].
        var profile = catalog.Resolve(character);

        Assert.Equal(2, profile.DamageDice);
    }

    [Fact]
    public void FindsReadiedWeaponInInventoryWhenRuntimeSlotIsNotPopulated()
    {
        var baseItems = new BaseItemCatalog(
        [
            new(new(3), WeaponDefinition()),
            new(new(17), WeaponDefinition() with
            {
                SmallDamageRolls = 2,
            }),
        ]);
        var catalog = CombatWeaponCatalog.FromBaseItems(
            baseItems,
            [new(3), new(17)],
            new(2, 1, 3));
        var character = new Character(
            new(
                new(1),
                "Fighter",
                Race.Human,
                CharacterClass.Fighter,
                0,
                0),
            new(),
            new());
        character.AddItem(new(
            new(1),
            "Synthetic armor",
            new(99),
            new StandardItemData(0, 0, 0))
        {
            Equipped = true,
        });
        character.AddItem(new(
            new(2),
            "Blade",
            new(17),
            new StandardItemData(0, 0, 0))
        {
            Equipped = true,
        });

        var profile = catalog.Resolve(character);

        Assert.Equal(2, profile.DamageDice);
    }

    [Fact]
    public void ResolvesNaturalAttackFromCurrentPhaseOneProfile()
    {
        // cbtacts.pas:272-278 CalcWeaponDamage: with nothing readied a
        // creature rolls curRolls/curDice/curMod[1] (runtime index 0), not
        // its phase-2 profile or a shared one. A red dragon's records hold
        // 1d8 for phase 1 and 3d10 for phase 2.
        var catalog = CombatWeaponCatalog.FromBaseItems(
            new BaseItemCatalog([new(new(3), WeaponDefinition())]),
            [new(3)],
            new(2, 1, 3));
        var monster = Monster();
        monster.Runtime.SetCurrentProfile(0, 4, 2, 8, 1);
        monster.Runtime.SetCurrentProfile(1, 2, 3, 10, 0);

        var profile = catalog.Resolve(monster);

        Assert.Equal(2, profile.DamageDice);
        Assert.Equal(8, profile.DamageSides);
        Assert.Equal(1, profile.DamageModifier);
        Assert.Null(profile.ItemType);
    }

    [Theory]
    // PORT DEFECT: the source rolls 0 dice or a 1-sided die too
    // (cbtacts.pas:274-276); no CombatWeaponProfile can hold them.
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    public void FallsBackToCatalogUnarmedProfileForAnInvalidNaturalProfile(
        byte rolls,
        byte dice)
    {
        var catalog = CombatWeaponCatalog.FromBaseItems(
            new BaseItemCatalog([new(new(3), WeaponDefinition())]),
            [new(3)],
            new(2, 1, 3));
        var monster = Monster();
        monster.Runtime.SetCurrentProfile(0, 2, rolls, dice, 0);

        var profile = catalog.Resolve(monster);

        Assert.Equal(1, profile.DamageDice);
        Assert.Equal(3, profile.DamageSides);
    }

    private static Character Monster() =>
        new(
            new(
                new(1),
                "Monster",
                Race.Monster,
                CharacterClass.Fighter,
                0,
                0),
            new(),
            new());

    private static BaseItemDefinition WeaponDefinition() =>
        new(
            0, 1, 1, 4, 0, 2, 0, 0,
            0, 1, 6, 0, 1, 0x08, 0);
}
