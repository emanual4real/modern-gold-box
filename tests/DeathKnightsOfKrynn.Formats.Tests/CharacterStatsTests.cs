using ModernGoldBox.Core.Items;
using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Items;
using Xunit;

namespace DeathKnightsOfKrynn.Formats.Tests;

// Expectations come from charhlp.pas (DKK): WeaponAdjust 338-374, AddItemArmorAdjust 407-438, RecalcStats 693-784,
// DexterityArmorAdjustment 836-850, StrToHitAdjust 888-904 and StrDamageAdjust 906-924.
public sealed class CharacterStatsTests
{
    private const byte Sword = 1;
    private const byte Mail = 2;
    private const byte Shield = 3;
    private const byte Ring = 4;
    private const byte Hoopak = 67;

    private static BaseItemTable Table()
    {
        var items = new BaseItem[129];
        items[Sword] = new(0, 1, 0, 0, 0, 0, 0, 0, 0, 1, 8, 0, 0, 0xFF, 0x04, 0);
        items[Mail] = new(2, 0, 0, 0, 0, 0, 0x80 | 5, 0, 0, 0, 0, 0, 0, 0xFF, 0, 0);
        items[Shield] = new(1, 1, 0, 0, 0, 0, 0x80 | 2, 0, 0, 0, 0, 0, 0, 0xFF, 0, 0);
        items[Ring] = new(9, 0, 0, 0, 0, 0, 0x80, 0, 0, 0, 0, 0, 0, 0xFF, 0, 0);
        items[Hoopak] = new(0, 1, 0, 0, 0, 0, 0, 0, 0, 1, 6, 0, 0, 0xFF, 0, 0);
        return new BaseItemTable(items);
    }

    private static Item It(byte type, bool equipped = true, sbyte plus = 0, sbyte save = 0, ushort weight = 0, byte quantity = 0) =>
        new("Item", type, [0, 0, 0], plus, save, equipped, 0, false, weight, quantity, 0, 0, 0, 0, null);

    private static DeathKnightsCharacter Hero(
        byte strength = 10,
        byte dexterity = 10,
        bool usesStrength = true,
        int armorClass = 0,
        Race race = Race.Human,
        params Item[] items)
    {
        var character = CombatRollsTests.Character(saves: 10);
        var abilities = character.Abilities.ToArray();
        abilities[0] = new(strength, strength);
        abilities[3] = new(dexterity, dexterity);
        return character.With(_w => {
            _w.Abilities = abilities;
            _w.ExceptionalStrength = 0;
            _w.Identity = character.Identity.With(_w => { _w.Race = race; });
            _w.Items = items;
            _w.Money = new Money(0, 0, 0);
            _w.Combat = character.Combat.With(_w => {
                _w.UsesStrength = usesStrength;
                _w.BaseArmorClass = armorClass;
                _w.BaseThac0 = 20;
                _w.BaseMovement = 12;
                _w.Side = 1;
                _w.Unarmed = [new AttackProfile(1, 1, 2, 0), new AttackProfile(0, 0, 0, 0)];
             });
         });
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, -4)]
    [InlineData(3, -4)]
    [InlineData(4, -3)]
    [InlineData(6, -1)]
    [InlineData(7, 0)]
    [InlineData(14, 0)]
    [InlineData(15, 1)]
    [InlineData(18, 4)]
    [InlineData(19, 4)]
    [InlineData(20, 4)]
    [InlineData(21, 5)]
    [InlineData(23, 5)]
    [InlineData(24, 6)]
    [InlineData(25, 6)]
    [InlineData(26, 0)]
    public void DexterityArmorFollowsTheTable(byte dexterity, int expected) =>
        Assert.Equal(expected, CharacterStats.DexterityArmorAdjustment(dexterity));

    [Theory]
    [InlineData(3, -3, -1)]
    [InlineData(5, -2, -1)]
    [InlineData(7, -1, 0)]
    [InlineData(10, 0, 0)]
    [InlineData(16, 0, 1)]
    [InlineData(17, 1, 1)]
    [InlineData(19, 3, 7)]
    [InlineData(25, 7, 14)]
    public void StrengthAdjustmentsFollowTheTables(byte strength, int toHit, int damage)
    {
        var hero = Hero(strength: strength);

        Assert.Equal(toHit, CharacterStats.StrToHitAdjust(hero));
        Assert.Equal(damage, CharacterStats.StrDamageAdjust(hero));
    }

    [Fact]
    public void StrengthAdjustmentsNeedTheStrengthBonus()
    {
        var hero = Hero(strength: 19, usesStrength: false);

        Assert.Equal(0, CharacterStats.StrToHitAdjust(hero));
        Assert.Equal(0, CharacterStats.StrDamageAdjust(hero));
    }

    [Fact]
    public void ItemsAreCountedAndWeighedWithTheirQuantityAndTheMoney()
    {
        var hero = Hero(items: [It(Sword, weight: 30), It(Mail, equipped: false, weight: 10, quantity: 3)]).With(_w => {
            _w.Money = new Money(5, 6, 7);
         });

        var equippedWeight = CharacterStats.Recalculate(hero, Table(), 0);

        Assert.Equal(2, hero.ItemCount);
        Assert.Equal(30 + 30 + 18, hero.Encumbrance);
        Assert.Equal(30, equippedWeight);
        Assert.Equal(1, hero.Combat.HandsEquipped);
    }

    // Lines 740-744: without a weapon the Strength bonuses go on THAC0 and the unarmed damage.
    [Fact]
    public void WithoutAWeaponStrengthAdjustsTheUnarmedAttack()
    {
        var hero = Hero(strength: 17);

        var combat = Recalculated(hero).Combat;

        Assert.Equal(21, combat.AdjustedThac0);
        Assert.Equal(1, combat.Current[0].Modifier);
        Assert.Equal(2, combat.Current[0].Dice);
    }

    [Fact]
    public void AWeaponSetsItsDiceAndAddsStrengthAndItsPlus()
    {
        var hero = Hero(strength: 17, items: [It(Sword, plus: 2)]);

        var combat = Recalculated(hero).Combat;

        Assert.Equal(20 + 1 + 2, combat.AdjustedThac0);
        Assert.Equal(1 + 2, combat.Current[0].Modifier);
        Assert.Equal(1, combat.Current[0].Rolls);
        Assert.Equal(8, combat.Current[0].Dice);
    }

    // Lines 363-366: a kender with a hoopak gains 2 on THAC0 only.
    [Fact]
    public void AKenderWithAHoopakGainsToHitOnly()
    {
        var hero = Hero(race: Race.Kender, items: [It(Hoopak)]);

        var combat = Recalculated(hero).Combat;

        Assert.Equal(22, combat.AdjustedThac0);
        Assert.Equal(0, combat.Current[0].Modifier);
    }

    [Fact]
    public void ArmorShieldAndRingsMakeTheArmorClass()
    {
        // Mail 5 + 1 is the best armor, magic body armor, so the ring's slot is cleared; the shield adds 2. The figures
        // are the stored bytes; the character holds 60 minus them.
        var hero = Hero(armorClass: 60, items: [It(Mail, plus: 1), It(Shield), It(Ring, plus: 2, save: 1)]);

        var result = Recalculated(hero);

        Assert.Equal(60 - (6 + 2), result.Combat.FrontArmorClass);
        Assert.Equal(60 - (6 + 0 + 0 - 2), result.Combat.RearArmorClass);
        Assert.Equal(1, result.Combat.SaveBonus);
    }

    [Fact]
    public void ARingCountsWithoutMagicBodyArmor()
    {
        var hero = Hero(armorClass: 60 - 5, items: [It(Ring, plus: 2)]);

        var result = Recalculated(hero);

        Assert.Equal(60 - (5 + 2), result.Combat.FrontArmorClass);
        Assert.Equal(60 - (5 + 0 + 2 - 2), result.Combat.RearArmorClass);
    }

    [Fact]
    public void DexterityAddsToTheArmorClass()
    {
        var result = Recalculated(Hero(dexterity: 16, armorClass: 60 - 3));

        Assert.Equal(60 - (3 + 2), result.Combat.FrontArmorClass);
    }

    // Line 765: the stored movement is half of RecalcMovement's rate, which doubles it.
    [Fact]
    public void MovementIsTheRecalculatedMovement()
    {
        var result = Recalculated(Hero());

        Assert.Equal(12, result.Combat.CurrentMovement);
    }

    private static DeathKnightsCharacter Recalculated(DeathKnightsCharacter character)
    {
        CharacterStats.Recalculate(character, Table(), 0);
        return character;
    }
}
