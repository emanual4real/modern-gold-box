using ModernGoldBox.Core;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Items;
using PoolOfRadiance.Core.Characters;

namespace PoolOfRadiance.Core.Tests;

/// <summary>RES12.PAS:649-766, RecalcCombatValues, and the routines it calls (lines 260-400, 796-906).</summary>
public sealed class PoolCombatValuesTests
{
    // Types: 36 a long sword (strength), 43 a long bow (dexterity and arrows), 73 arrows, 50 armor, 59 a shield.
    private static BaseItemTable Table()
    {
        var items = new BaseItem[BaseItemTable.Count];
        items[36] = Kind(slot: 0, hands: 1, rolls: 1, dice: 8, flags: 0x04);
        items[43] = Kind(slot: 0, hands: 2, rolls: 1, dice: 6, flags: 0x03);
        items[73] = Kind(slot: 9, hands: 0);
        items[50] = Kind(slot: 2, hands: 0, armor: 0x80 | 55);
        items[59] = Kind(slot: 1, hands: 1, armor: 0x81);
        return new BaseItemTable(items);
    }

    private static BaseItem Kind(byte slot, byte hands, byte rolls = 0, byte dice = 0, byte flags = 0, byte armor = 0) =>
        new(slot, hands, 0, 0, 0, 0, armor, 0, 0, rolls, dice, 0, 0, 0xFF, flags, 0);

    private static Item Readied(byte type, sbyte plus = 0, ushort weight = 10) =>
        new("", type, [type, 0, 0], plus, 0, true, 0, false, weight, 0, 0, 0, 0, 0, null);

    private static PoolCharacter Fighter(byte strength, byte dexterity, params Item[] items)
    {
        var character = new PoolCharacter { ToHit = 40, BaseArmorClass = 50, Movement = 12, BaseDamageSides = 2 };
        character.Abilities[(int)Ability.Strength] = strength;
        character.Abilities[(int)Ability.Dexterity] = dexterity;
        character.Items.AddRange(items);
        return character;
    }

    private static PoolCombat Values(PoolCharacter character)
    {
        PoolCombatValues.Recalculate(character, Table());
        return character.Combat;
    }

    [Fact]
    public void BareHandsTakeStrengthAndTheArmorClassTakesDexterity()
    {
        var character = Fighter(18, 16);
        character.ExceptionalStrength = 100;

        var values = Values(character);

        Assert.Equal((43, 1, 2, 6), (values.ToHit, values.DamageRolls, values.DamageSides, values.DamageModifier));
        Assert.Equal((52, 48, 12), (values.ArmorClass, values.RearArmorClass, values.Movement));
        Assert.Equal(8, ((IPartyMember)character).ArmorClass);
    }

    // RES12.PAS:706-712 and StrengthAttackAdjustment: a monster hits with its own dice, and takes Strength only when
    // its record says so.
    [Fact]
    public void BareHandsUseTheCreaturesOwnDice()
    {
        var character = Fighter(18, 10);
        character.BaseDamageRolls = 2;
        character.BaseDamageSides = 4;
        character.BaseDamageModifier = 1;
        character.UsesStrength = false;

        var values = Values(character);

        Assert.Equal((character.ToHit, 2, 4, 1), (values.ToHit, values.DamageRolls, values.DamageSides, values.DamageModifier));
    }

    [Fact]
    public void AWeaponsDiceReplaceTheBareHands()
    {
        var values = Values(Fighter(17, 10, Readied(36, plus: 2)));

        Assert.Equal((43, 1, 8, 3), (values.ToHit, values.DamageRolls, values.DamageSides, values.DamageModifier));
    }

    [Fact]
    public void AnElfHitsBetterWithALongSword()
    {
        var character = Fighter(10, 10, Readied(36));
        character.Race = Race.Elf;

        var values = Values(character);

        Assert.Equal((41, 0), (values.ToHit, values.DamageModifier));
    }

    [Fact]
    public void ABowTakesDexterityAndTheArrowsPlus()
    {
        var values = Values(Fighter(18, 18, Readied(43), Readied(73, plus: 1)));

        Assert.Equal((44, 1), (values.ToHit, values.DamageModifier));
    }

    [Theory]
    [InlineData(150, 0, 12)]
    [InlineData(151, 0, 9)]
    [InlineData(400, 0, 6)]
    [InlineData(400, 1, 9)]
    public void ArmorSlowsByItsWeight(int weight, sbyte plus, byte movement)
    {
        var values = Values(Fighter(18, 10, Readied(50, plus, (ushort)weight)));

        Assert.Equal(movement, values.Movement);
    }

    [Fact]
    public void ArmorAndShieldSetTheArmorClass()
    {
        var values = Values(Fighter(10, 10, Readied(50), Readied(59)));

        Assert.Equal((56, 53), (values.ArmorClass, values.RearArmorClass));
    }

    [Theory]
    [InlineData(512, 12)]
    [InlineData(513, 9)]
    [InlineData(769, 6)]
    [InlineData(1025, 3)]
    public void ALoadPastTheAllowanceSlows(int coins, byte movement)
    {
        var character = Fighter(10, 10);
        character.Coins[0] = (ushort)coins;

        Assert.Equal(movement, Values(character).Movement);
    }
}
