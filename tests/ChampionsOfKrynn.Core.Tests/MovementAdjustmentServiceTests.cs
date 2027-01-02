using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class MovementAdjustmentServiceTests
{
    private readonly MovementAdjustmentService service =
        new(new BaseItemCatalog(
        [
            new(new(1), Definition(2)),
            new(new(2), Definition(0)),
        ]));

    [Theory]
    [InlineData(150, 0, 12)]
    [InlineData(151, 0, 9)]
    [InlineData(399, 0, 9)]
    [InlineData(400, 0, 6)]
    [InlineData(400, 1, 9)]
    [InlineData(150, 1, 12)]
    public void ArmorUsesWeightBandsAndMagicBoost(
        ushort weight,
        sbyte plus,
        byte expected)
    {
        var character = CreateCharacter();
        var armor = CreateItem(1, weight, plus);

        service.AdjustArmor(character, armor);

        Assert.Equal<byte?>(expected, character.Runtime.CurrentMovement);
    }

    [Fact]
    public void NonBodyArmorDoesNotChangeMovement()
    {
        var character = CreateCharacter();
        character.Runtime.CurrentMovement = 8;

        service.AdjustArmor(
            character,
            CreateItem(2, 1000, 1));

        Assert.Equal<byte?>(8, character.Runtime.CurrentMovement);
    }

    [Theory]
    [InlineData(512, 12)]
    [InlineData(513, 9)]
    [InlineData(768, 9)]
    [InlineData(769, 6)]
    [InlineData(1024, 6)]
    [InlineData(1025, 3)]
    public void EncumbranceOnlyLowersMovementAtSourceBands(
        ushort encumbrance,
        byte expected)
    {
        var character = CreateCharacter();
        character.Runtime.Encumbrance = encumbrance;

        service.AdjustEncumbrance(character);

        Assert.Equal<byte?>(expected, character.Runtime.CurrentMovement);
    }

    [Fact]
    public void EncumbranceNeverRaisesArmorReducedMovement()
    {
        var character = CreateCharacter();
        character.Runtime.CurrentMovement = 6;
        character.Runtime.Encumbrance = 1;

        service.AdjustEncumbrance(character);

        Assert.Equal<byte?>(6, character.Runtime.CurrentMovement);
    }

    [Fact]
    public void EncumbranceDoesNotReplaceExplicitZeroMovement()
    {
        var character = CreateCharacter();
        character.Runtime.CurrentMovement = 0;
        character.Runtime.Encumbrance = 513;

        service.AdjustEncumbrance(character);

        Assert.Equal<byte?>(0, character.Runtime.CurrentMovement);
    }

    private static Character CreateCharacter()
    {
        var character = new Character(
            new(
                new(1),
                "Mover",
                Race.Human,
                CharacterClass.Fighter,
                0,
                0),
            new(),
            new())
        {
            Progression = new()
            {
                MovementBase = 12,
            },
        };
        character.Abilities[Ability.Strength] = new(10, 10);
        return character;
    }

    private static Item CreateItem(
        byte type,
        ushort weight,
        sbyte plus) =>
        new(
            new(type),
            $"Item {type}",
            new(type),
            new StandardItemData(0, 0, 0))
        {
            Weight = weight,
            Plus = plus,
            Equipped = true,
        };

    private static BaseItemDefinition Definition(byte slot) =>
        new(
            slot, 0, 0, 0, 0, 0, 0, 0,
            0, 0, 0, 0, 0, 0, 0);
}
