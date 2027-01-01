using ModernGoldBox.Core.Items;
using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;
using DeathKnightsOfKrynn.Core.Items;
using Xunit;

namespace DeathKnightsOfKrynn.Formats.Tests;

// Expectations come from viewchar.pas (DKK) ToggleReadyItem 610-678 and combatai.pas EquipWeaponAndArmor 608-722, with
// RecalcStats (charhlp.pas:693-784) run on the creature each time.
public sealed class CreatureEquipmentTests
{
    private const byte Sword = 1;
    private const byte Shield = 2;
    private const byte Bow = 3;
    private const byte Arrows = 30;
    private const byte Hoopak = 67;
    private const byte Restricted = 5;
    private const byte Axe = 6;
    private const byte Helm = 7;

    private static BaseItemTable Table()
    {
        var items = new BaseItem[129];
        items[Sword] = new(0, 1, 0, 0, 0, 0, 0, 0, 0, 1, 8, 0, 0, 0xFF, 0x04, 0);
        items[Axe] = new(0, 1, 0, 0, 0, 0, 0, 0, 0, 1, 6, 0, 0, 0xFF, 0x04, 0);
        items[Shield] = new(1, 1, 0, 0, 0, 0, 0x80 | 2, 0, 0, 0, 0, 0, 0, 0xFF, 0, 0);
        items[Bow] = new(0, 2, 0, 0, 0, 2, 0, 0, 0, 1, 6, 0, 9, 0xFF, 0x09, 0);
        items[Arrows] = new(8, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0xFF, 0, 0);
        items[Hoopak] = new(0, 1, 0, 0, 0, 0, 0, 0, 0, 1, 6, 0, 0, 0xFF, 0, 0);
        items[Helm] = new(3, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0xFF, 0, 0);
        items[Restricted] = new(0, 1, 0, 0, 0, 0, 0, 0, 0, 1, 6, 0, 0, 0x00, 0, 0);
        return new BaseItemTable(items);
    }

    private static Item It(byte type, bool equipped = false, bool cursed = false, sbyte plus = 0) =>
        new("Item " + type, type, [0, 0, 0], plus, 0, equipped, 0, cursed, 0, 1, 0, 0, 0, 0, null);

    private static RoundCreature Creature(Race race = Race.Human, params Item[] items)
    {
        var character = CombatRollsTests.Character(saves: 10);
        var abilities = character.Abilities.ToArray();
        abilities[0] = new(10, 10);
        abilities[3] = new(10, 10);
        character = character.With(_w => {
            _w.Abilities = abilities;
            _w.Identity = character.Identity.With(_w => { _w.Race = race; });
            _w.Items = items;
            _w.Money = new Money(0, 0, 0);
            _w.Combat = character.Combat.With(_w => {
                _w.ClassMask = 0xFF;
                _w.BaseThac0 = 20;
                _w.BaseArmorClass = 60;
                _w.BaseMovement = 12;
                _w.Side = 1;
                _w.HandsEquipped = 0;
                _w.Unarmed = [new AttackProfile(1, 1, 2, 0), new AttackProfile(0, 0, 0, 0)];
             });
         });
        return new RoundCreature(character);
    }

    private sealed class Host : ICreatureEquipmentHost
    {
        public List<string> Lines { get; } = [];
        public List<string> Effects { get; } = [];
        public int Adjacent { get; set; }
        public bool InCombat { get; set; } = true;
        public int CountAdjacentTargets(RoundCreature creature) => Adjacent;
        public void ToggleItemEffect(RoundCreature creature, Item item, bool equipping) =>
            Effects.Add($"{item.Type} {equipping}");
        public void PrintBottomLine(string message) => Lines.Add(message);
        public void RecalcAttacksLeft(RoundCreature creature) => Lines.Add("attacks");
        public void PrintCreatureInfo(RoundCreature creature) => Lines.Add("info");
    }

    [Fact]
    public void ReadiesTheBestWeaponAndRecalculatesTheCreature()
    {
        var creature = Creature(items: [It(Axe), It(Sword, plus: 1)]);
        var host = new Host();

        CreatureEquipment.Equip(creature, Table(), 0, host);

        Assert.False(creature.Character.Items[0].Equipped);
        Assert.True(creature.Character.Items[1].Equipped);
        Assert.Equal(8, creature.Character.Combat.Current[0].Dice);
        Assert.Equal(1, creature.Character.Combat.Current[0].Modifier);
        Assert.Equal(21, creature.Character.Combat.AdjustedThac0);
        Assert.Equal(1, creature.Character.Combat.HandsEquipped);
        Assert.Contains("info", host.Lines);
    }

    [Fact]
    public void ReadiesTheShieldAndCountsItsArmor()
    {
        var creature = Creature(items: [It(Sword), It(Shield, plus: 1)]);

        CreatureEquipment.Equip(creature, Table(), 0, new Host());

        Assert.True(creature.Character.Items[1].Equipped);
        Assert.Equal(2, creature.Character.Combat.HandsEquipped);
        Assert.Equal(60 - 3, creature.Character.Combat.FrontArmorClass);
    }

    [Fact]
    public void ABowPutsTheShieldAway()
    {
        var creature = Creature(items: [It(Shield, equipped: true), It(Bow), It(Arrows, equipped: true)]);
        creature.Character = creature.Character.With(_w => {
            _w.Combat = creature.Character.Combat.With(_w => { _w.HandsEquipped = 1; });
         });

        CreatureEquipment.Equip(creature, Table(), 0, new Host { Adjacent = 0 });

        Assert.False(creature.Character.Items[0].Equipped);
        Assert.True(creature.Character.Items[1].Equipped);
        Assert.Equal(2, creature.Character.Combat.HandsEquipped);
    }

    [Fact]
    public void ACursedWeaponIsNeverPutAway()
    {
        var creature = Creature(items: [It(Axe, equipped: true, cursed: true), It(Sword)]);
        var host = new Host();

        CreatureEquipment.Equip(creature, Table(), 0, host);

        Assert.True(creature.Character.Items[0].Equipped);
        Assert.False(creature.Character.Items[1].Equipped);
    }

    [Fact]
    public void AnItemOfAnotherClassIsRefused()
    {
        var creature = Creature(items: [It(Restricted)]);
        var host = new Host();
        var equipment = new CreatureEquipment(creature, Table(), 0, host);

        equipment.ToggleReadyItem(creature.Character.Items[0]);

        Assert.Equal(["Wrong Class"], host.Lines);
        Assert.False(creature.Character.Items[0].Equipped);
    }

    [Fact]
    public void ASecondWeaponIsRefusedWhileTheFirstIsInHand()
    {
        // viewchar.pas:668-669: the name is built from the name ids (18, Long Sword), whatever the item's name field holds.
        var sword = It(Sword, equipped: true).With(_w => { _w.NameIds = [18, 0, 0]; _w.Quantity = 0; });
        var creature = Creature(items: [sword, It(Axe)]);
        var host = new Host();
        var equipment = new CreatureEquipment(creature, Table(), 0, host);

        equipment.ToggleReadyItem(creature.Character.Items[1]);

        Assert.Equal(["already using Long Sword "], host.Lines);
    }

    [Fact]
    public void AnItemThatNeedsTooManyHandsIsRefused()
    {
        var creature = Creature(items: [It(Sword, equipped: true), It(Shield, equipped: true), It(Helm)]);
        creature.Character = creature.Character.With(_w => {
            _w.Combat = creature.Character.Combat.With(_w => { _w.HandsEquipped = 2; });
         });
        var host = new Host { InCombat = false };
        var equipment = new CreatureEquipment(creature, Table(), 0, host);

        equipment.ToggleReadyItem(creature.Character.Items[2]);

        Assert.Equal(["Your hands are full!"], host.Lines);
    }

    [Fact]
    public void TheHoopakIsForKenderOnly()
    {
        var human = Creature(items: [It(Hoopak)]);
        var host = new Host();
        new CreatureEquipment(human, Table(), 0, host).ToggleReadyItem(human.Character.Items[0]);

        var kender = Creature(Race.Kender, It(Hoopak));
        new CreatureEquipment(kender, Table(), 0, host).ToggleReadyItem(kender.Character.Items[0]);

        Assert.Equal(["Usable Only By Kender"], host.Lines);
        Assert.True(kender.Character.Items[0].Equipped);
    }

    [Fact]
    public void ACursedItemCannotBePutAway()
    {
        var creature = Creature(items: [It(Sword, equipped: true, cursed: true)]);
        var host = new Host();
        var equipment = new CreatureEquipment(creature, Table(), 0, host);

        equipment.ToggleReadyItem(creature.Character.Items[0]);

        Assert.Equal(["It's Cursed"], host.Lines);
        Assert.True(creature.Character.Items[0].Equipped);
    }

    [Fact]
    public void AMagicalItemTogglesItsEffect()
    {
        var creature = Creature(items: [It(Sword).With(_w => { _w.Special = 0x82; })]);
        var host = new Host();
        var equipment = new CreatureEquipment(creature, Table(), 0, host);

        equipment.ToggleReadyItem(creature.Character.Items[0]);
        equipment.ToggleReadyItem(creature.Character.Items[0]);

        Assert.Equal(["1 True", "1 False"], host.Effects);
    }
}
