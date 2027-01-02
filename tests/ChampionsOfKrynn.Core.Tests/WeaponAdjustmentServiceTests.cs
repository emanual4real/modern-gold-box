using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class WeaponAdjustmentServiceTests
{
    [Fact]
    public void AdjustsMissileStrengthItemAndAmmoBonuses()
    {
        var character = CreateCharacter(
            Race.Human,
            strength: 19,
            dexterity: 18);
        character.Progression = new()
        {
            BaseThac0 = 20,
            UsesStrength = true,
        };
        var weapon = CreateItem(1, plus: 1);
        var ammo = CreateItem(2, slot: 11, plus: 2);
        character.AddItem(weapon);
        character.AddItem(ammo);
        var service = CreateService(
            (1, Definition(0, 2, 6, -1, 4, 0x07)),
            (2, Definition(11, 0, 0, 0, 0, 0)));

        var adjusted = service.Adjust(character);

        Assert.True(adjusted);
        Assert.Equal<byte?>(29, character.Runtime.AdjustedThac0);
        Assert.Equal(2, character.Runtime.CurrentRolls[0]);
        Assert.Equal(6, character.Runtime.CurrentDice[0]);
        Assert.Equal(9, character.Runtime.CurrentModifiers[0]);
    }

    [Fact]
    public void ElfAndKenderBonusesAffectThac0Only()
    {
        var elf = CreateCharacter(Race.QualinestiElf);
        elf.AddItem(CreateItem(18, plus: 1));
        var kender = CreateCharacter(Race.Kender);
        kender.AddItem(CreateItem(67, plus: 1));
        var service = CreateService(
            (18, Definition(0, 1, 8, 0, 1, 0)),
            (67, Definition(0, 1, 6, 0, 1, 0)));

        service.Adjust(elf);
        service.Adjust(kender);

        Assert.Equal<byte?>(22, elf.Runtime.AdjustedThac0);
        Assert.Equal(1, elf.Runtime.CurrentModifiers[0]);
        Assert.Equal<byte?>(23, kender.Runtime.AdjustedThac0);
        Assert.Equal(1, kender.Runtime.CurrentModifiers[0]);
    }

    [Fact]
    public void MissingReadiedWeaponLeavesRuntimeUnchanged()
    {
        var character = CreateCharacter(Race.Human);
        character.Progression.BaseThac0 = 30;
        var service = CreateService(
            (1, Definition(0, 1, 8, 0, 1, 0)));

        Assert.False(service.Adjust(character));
        Assert.Null(character.Runtime.AdjustedThac0);
    }

    private static WeaponAdjustmentService CreateService(
        params (byte Type, BaseItemDefinition Definition)[] rows) =>
        new(new(rows.Select(row =>
            new KeyValuePair<ItemTypeId, BaseItemDefinition>(
                new(row.Type),
                row.Definition))));

    private static BaseItemDefinition Definition(
        byte slot,
        byte rolls,
        byte dice,
        sbyte modifier,
        byte range,
        byte properties) =>
        new(
            slot, 0, 0, 0, 0, 0, 0, 0,
            0, rolls, dice, modifier, range, 0, properties);

    private static Character CreateCharacter(
        Race race,
        byte strength = 10,
        byte dexterity = 10)
    {
        var character = new Character(
            new(
                new(1),
                "Weapon",
                race,
                CharacterClass.Fighter,
                0,
                0),
            new(),
            new());
        character.Progression = new() { BaseThac0 = 20 };
        character.Abilities[Ability.Strength] =
            new(strength, strength);
        character.Abilities[Ability.Dexterity] =
            new(dexterity, dexterity);
        return character;
    }

    private static Item CreateItem(
        byte type,
        sbyte plus = 0,
        byte slot = 0) =>
        new(
            new(type),
            $"Item {type}",
            new(type),
            new StandardItemData(0, 0, 0))
        {
            Plus = plus,
            Equipped = true,
        };
}
