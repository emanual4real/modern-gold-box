using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class EquipmentRecalculationServiceTests
{
    [Fact]
    public void RecalculatesArmorWeaponMovementAndAttackLevel()
    {
        var character = CreateCharacter();
        var armor = CreateItem(1, slot: 2, weight: 200);
        var shield = CreateItem(2, slot: 1, plus: 1);
        var weapon = CreateItem(3, slot: 0);
        character.AddItem(armor);
        character.AddItem(shield);
        character.AddItem(weapon);
        var service = CreateService(
            (1, Definition(2, 0x85)),
            (2, Definition(1, 0x84, 0)),
            (3, Definition(0, 0, 1, 8, -1, 0)));

        service.Recalculate(character);

        Assert.Equal(-5, character.Runtime.FrontArmorClass);
        Assert.Equal(2, character.Runtime.RearArmorClass);
        Assert.Equal<byte?>(9, character.Runtime.CurrentMovement);
        Assert.Equal<byte?>(20, character.Runtime.AdjustedThac0);
        Assert.Equal(1, character.Runtime.CurrentRolls[0]);
        Assert.Equal(8, character.Runtime.CurrentDice[0]);
        Assert.Equal(3, character.Runtime.AttackLevel);
    }

    [Fact]
    public void MagicBodyArmorCancelsRingBonus()
    {
        var character = CreateCharacter();
        character.AddItem(CreateItem(
            1,
            slot: 2,
            plus: 2,
            weight: 10));
        character.AddItem(CreateItem(2, slot: 9, plus: 4));
        var service = CreateService(
            (1, Definition(2, 0x85)),
            (2, Definition(9, 0x80)));

        service.Recalculate(character);

        Assert.Equal(0, character.Runtime.FrontArmorClass);
        Assert.Equal(2, character.Runtime.RearArmorClass);
    }

    [Fact]
    public void RecalculationPreservesNegativeArmorClassInsteadOfWrapping()
    {
        var character = CreateCharacter();
        character.Progression = new()
        {
            BaseArmorClass = -5,
            MovementBase = 12,
        };
        character.Abilities[Ability.Dexterity] = new(3, 3);
        var service = CreateService();

        service.Recalculate(character);

        Assert.Equal(-1, character.Runtime.FrontArmorClass);
        Assert.Equal(-3, character.Runtime.RearArmorClass);
    }

    [Fact]
    public void UnarmedProfileUsesStrengthAdjustments()
    {
        var character = CreateCharacter();
        character.Progression = new()
        {
            BaseThac0 = 20,
            BaseArmorClass = 0,
            MovementBase = 12,
            UsesStrength = true,
        };
        character.Abilities[Ability.Strength] = new(18, 18);
        character.Progression.ExceptionalStrength = 100;
        character.Runtime.SetUnarmedProfile(0, 1, 4, 1);
        var service = CreateService();

        service.Recalculate(character);

        Assert.Equal<byte?>(23, character.Runtime.AdjustedThac0);
        Assert.Equal(7, character.Runtime.CurrentModifiers[0]);
    }

    private static EquipmentRecalculationService CreateService(
        params (byte Type, BaseItemDefinition Definition)[] rows) =>
        new(new(rows.Select(row =>
            new KeyValuePair<ItemTypeId, BaseItemDefinition>(
                new(row.Type),
                row.Definition))));

    private static BaseItemDefinition Definition(
        byte slot,
        byte armorDescription,
        byte rolls = 0,
        byte dice = 0,
        sbyte modifier = 0,
        byte properties = 0) =>
        new(
            slot, 0, 0, 0, 0, 0,
            armorDescription,
            0, 0,
            rolls, dice, modifier, 0, 0, properties);

    private static Character CreateCharacter()
    {
        var character = new Character(
            new(
                new(1),
                "Equipped",
                Race.Human,
                CharacterClass.Fighter,
                0,
                0),
            new(),
            new())
        {
            Progression = new()
            {
                BaseThac0 = 20,
                BaseArmorClass = 0,
                MovementBase = 12,
            },
        };
        character.Abilities[Ability.Strength] = new(10, 10);
        character.Abilities[Ability.Dexterity] = new(10, 10);
        character.Progression.SetClassLevel(2, 3);
        character.Runtime.SetUnarmedProfile(0, 1, 3, 0);
        return character;
    }

    private static Item CreateItem(
        byte type,
        byte slot,
        ushort weight = 0,
        sbyte plus = 0) =>
        new(
            new(type),
            $"Item {type}",
            new(type),
            new StandardItemData(0, 0, 0))
        {
            Equipped = true,
            Weight = weight,
            Plus = plus,
        };
}
