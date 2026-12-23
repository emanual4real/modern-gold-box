using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CombatWeaponPriorityServiceTests
{
    [Fact]
    public void CalculatesBasePlusModifierRateAndHandBonuses()
    {
        // combatai.pas:712-734.
        var character = CreateCharacter();
        var item = Weapon(
            plus: 2,
            special: 0,
            effect: 0);
        var definition = Definition(
            hands: 1,
            rolls: 3,
            dice: 4,
            modifier: 2,
            rateOfFire: 3,
            properties: 0x08);

        var priority =
            new CombatWeaponPriorityService().Calculate(
                character,
                item,
                definition,
                targetIsUndead: false);

        Assert.Equal(39, priority);
    }

    [Theory]
    [InlineData(false, 4)]
    [InlineData(true, 11)]
    public void HolyWaterUsesEightAgainstUndeadTarget(
        bool targetIsUndead,
        int expected)
    {
        var character = CreateCharacter();
        var item = Weapon(
            plus: 0,
            special: 0,
            effect: 0,
            KnownItemTypes.HolyWaterVial);
        var definition = Definition(
            hands: 1,
            rolls: 1,
            dice: 1,
            modifier: 0,
            rateOfFire: 0,
            properties: 0);

        var priority =
            new CombatWeaponPriorityService().Calculate(
                character,
                item,
                definition,
                targetIsUndead);

        Assert.Equal(expected, priority);
    }

    [Theory]
    [InlineData(0x84, 2, false, 0)]
    [InlineData(0, 83, false, 0)]
    [InlineData(0, 0, true, 0)]
    [InlineData(0, 0, false, 12)]
    public void RejectsHandsAlignmentEffectAndCursedWeapons(
        byte special,
        byte effect,
        bool cursed,
        int expected)
    {
        var character = CreateCharacter();
        var item = Weapon(
            plus: 0,
            special,
            effect,
            cursed: cursed);
        var definition = Definition(
            hands: 2,
            rolls: 3,
            dice: 4,
            modifier: 0,
            rateOfFire: 1,
            properties: 0);

        var priority =
            new CombatWeaponPriorityService().Calculate(
                character,
                item,
                definition,
                targetIsUndead: false);

        Assert.Equal(expected, priority);
    }

    [Fact]
    public void RejectsWeaponWhenAvailableHandsWouldExceedThree()
    {
        var character = CreateCharacter();
        character.Runtime.HandsEquipped = 2;
        var priority = new CombatWeaponPriorityService().Calculate(
            character,
            Weapon(0, 0, 0),
            Definition(2, 3, 4, 0, 1, 0),
            targetIsUndead: false);

        Assert.Equal(0, priority);
    }

    private static Character CreateCharacter() =>
        new(
            new(
                new(1),
                "Priority",
                Race.Human,
                CharacterClass.Fighter,
                0,
                1),
            new(),
            new());

    private static BaseItemDefinition Definition(
        byte hands,
        byte rolls,
        byte dice,
        sbyte modifier,
        byte rateOfFire,
        byte properties) =>
        new(
            0,
            hands,
            0,
            0,
            0,
            rateOfFire,
            0,
            0,
            0,
            rolls,
            dice,
            modifier,
            0,
            0xff,
            properties);

    private static Item Weapon(
        sbyte plus,
        byte special,
        byte effect,
        ItemTypeId? type = null,
        bool cursed = false) =>
        new(
            new(1),
            "Weapon",
            type ?? new(1),
            new StandardItemData(
                0,
                effect,
                special))
        {
            Plus = plus,
            Cursed = cursed,
        };
}
