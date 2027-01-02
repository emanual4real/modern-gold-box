using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Formats.Scripting;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Formats.Tests;

public sealed class EclRobServiceTests
{
    [Fact]
    public void RobsMoneyAndWeightAdjustedItemsFromCurrent()
    {
        var current = Character(1);
        var untouched = Character(2);
        current.Money =
            new(101, 99, 77, 55, 33, 11, 9);
        current.AddItem(Item(1, 300));
        current.AddItem(Item(2, 10));
        var party = new Party([current, untouched]);

        var result = Assert.Single(
            new EclRobService(
                    new FixedRandom(1))
                .Apply(
                    party,
                    [0, 50, 100]));

        Assert.Equal(
            current.Identity.Id,
            result.Target);
        Assert.Equal(
            new Money(50, 49, 38, 27, 16, 5, 4),
            result.MoneyAfter);
        Assert.Equal(
            [new ItemId(1), new ItemId(2)],
            result.RemovedItems);
        Assert.Empty(current.Inventory);
        Assert.Equal(
            new Money(100, 100, 100, 100, 100, 100, 100),
            untouched.Money);
    }

    [Fact]
    public void WholeFlagAppliesToEveryPartyMember()
    {
        var first = Character(1);
        var second = Character(2);
        var party = new Party([first, second]);

        var results =
            new EclRobService(
                    new FixedRandom(100))
                .Apply(
                    party,
                    [1, 25, 0]);

        Assert.Equal(2, results.Count);
        Assert.All(
            results,
            result => Assert.Equal(
                new Money(75, 75, 75, 75, 75, 75, 75),
                result.MoneyAfter));
    }

    [Fact]
    public void PartyHandlerRecordsRobResult()
    {
        var party = new Party(
        [
            Character(1),
        ]);
        var handler =
            new EclPartyEventHandler(
                party,
                random: new FixedRandom(100));
        handler.Handle(
            new(
                EclEventKind.Rob,
                Values: [0, 50, 0]),
            new EclSession(
                new EclScript(
                    [0x8000, 0x8000, 0x8000, 0x8000, 0x8000],
                    new byte[1],
                    0)));

        Assert.Single(handler.RobResults);
    }

    [Fact]
    public void RobbedEquippedItemRunsUnreadyEffectCallback()
    {
        // RobItems, eclmenu.pas:1057-1068 calls ToggleReadyItem first.
        var character = Character(1);
        character.Abilities[Ability.Strength] = new(10, 10);
        character.Runtime.ClassMask = 0x08;
        var item = new Item(
            new(1),
            "Strength scroll",
            new(40),
            new ScrollData(
                new(new(0), false),
                new(new(SpellKind.BlessCleric), false),
                new(new(SpellKind.DetectMagicCleric), true)));
        character.AddItem(item);
        var equipment = new EquipmentCommand(
            new BaseItemCatalog(
            [
                new(
                    new(40),
                    new(
                        Slot: 0,
                        Hands: 0,
                        LargeDamageRolls: 0,
                        LargeDamageDice: 0,
                        LargeDamageModifier: 0,
                        RateOfFire: 0,
                        ArmorDescription: 0,
                        DefenseFlags: 0,
                        WeaponFlag: 0,
                        SmallDamageRolls: 0,
                        SmallDamageDice: 0,
                        SmallDamageModifier: 0,
                        Range: 0,
                        ClassMask: 0x08,
                        Properties: 0)),
            ]));
        Assert.True(
            equipment.Toggle(character, item).Succeeded);
        Assert.Equal(
            19,
            character.Abilities[Ability.Strength].Current);

        new EclRobService(
                new FixedRandom(1),
                equipment)
            .Apply(
                new Party([character]),
                [0, 0, 100]);

        Assert.Empty(character.Inventory);
        Assert.Equal(
            10,
            character.Abilities[Ability.Strength].Current);
    }

    private static Character Character(int id)
    {
        var character = new Character(
            new CharacterIdentity(
                new(id),
                $"Hero {id}",
                Race.Human,
                CharacterClass.Fighter,
                0,
                0),
            new(),
            new())
        {
            Money =
                new(100, 100, 100, 100, 100, 100, 100),
        };
        return character;
    }

    private static Item Item(
        int id,
        ushort weight) =>
        new(
            new(id),
            $"Item {id}",
            new(39),
            new StandardItemData(
                0,
                0,
                0))
        {
            Weight = weight,
        };

    private sealed class FixedRandom(
        int value) : IRandom
    {
        public int Next(
            int minimumInclusive,
            int maximumInclusive) =>
            Math.Clamp(
                value,
                minimumInclusive,
                maximumInclusive);
    }
}
