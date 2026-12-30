using ModernGoldBox.Core.Combat;
using ModernGoldBox.Core.Items;
using Krynn.Core.Combat;
using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;
using DeathKnightsOfKrynn.Core.Items;
using Xunit;

namespace DeathKnightsOfKrynn.Formats.Tests;

// Expectations come from combatai.pas (DKK): EquipWeaponAndArmor 608-722 and CalcWeaponPriority 583-601.
public sealed class WeaponAndArmorEquipperTests
{
    private const byte Dagger = 1;
    private const byte Sword = 2;
    private const byte Bow = 3;
    private const byte Shield = 4;
    private const byte Arrows = 30;

    private static BaseItem Info(byte slot, byte hands, byte rolls, byte dice, byte range = 0, byte flags = 0, byte rate = 0) =>
        new(slot, hands, 0, 0, 0, rate, 0, 0, 0, rolls, dice, 0, range, 0xFF, flags, 0);

    private static BaseItemTable Table()
    {
        var items = new BaseItem[129];
        items[Dagger] = Info(0, 1, 1, 4);                          // 4 + 3 = 7
        items[Sword] = Info(0, 1, 1, 8);                           // 8 + 3 = 11
        items[Bow] = Info(0, 2, 1, 6, range: 9, flags: 0x09, rate: 2); // 6 + (2 - 1) * 2 = 8
        items[Shield] = Info(1, 1, 0, 0);
        items[Arrows] = Info(8, 0, 0, 0);
        return new BaseItemTable(items);
    }

    private static Item It(byte type, bool equipped = false, bool cursed = false, sbyte plus = 0) =>
        new("Item", type, [0, 0, 0], plus, 0, equipped, 0, cursed, 0, 1, 0, 0, 0, 0, null);

    private static DeathKnightsCharacter With(params Item[] items) =>
        CombatRollsTests.Character(saves: 10).With(_w => {
            _w.Items = items;
            _w.Combat = CombatRollsTests.Character(saves: 10).Combat.With(_w => {
                _w.Unarmed = [new AttackProfile(1, 1, 2, 0), new AttackProfile(0, 0, 0, 0)];
                _w.ClassMask = 0xFF;
             });
         });

    // The services keep the equipped items, and RecalcStats totals their hands, as charhlp.pas:709-745 does.
    private sealed class FakeEquipment(BaseItemTable table, IEnumerable<Item> worn, int adjacent = 0) : IEquipmentServices<Item>
    {
        public List<Item> Worn { get; } = [.. worn];
        public List<string> Log { get; } = [];
        public byte HandsEquipped { get; set; } = (byte)worn.Sum(item => table[item.Type].Hands);

        public Item? Equipped(int slot) => Worn.FirstOrDefault(item => slot switch
        {
            11 => item.Type == Arrows,
            _ => table[item.Type].Slot == slot,
        });

        public int CountAdjacentTargets() => adjacent;

        public void ToggleReadyItem(Item? item)
        {
            Log.Add(item is null ? "toggle nil" : $"toggle {item.Type}");
            if (item is null)
            {
                return;
            }

            if (Worn.RemoveAll(other => ReferenceEquals(other, item)) == 0)
            {
                Worn.Add(item);
            }
        }

        public void RecalcStats()
        {
            Log.Add("stats");
            HandsEquipped = (byte)Worn.Sum(item => table[item.Type].Hands);
        }

        public void RecalcAttacksLeft() => Log.Add("attacks");

        public void PrintCreatureInfo() => Log.Add("print");
    }

    [Fact]
    public void ReadiesTheBestMeleeWeapon()
    {
        var sword = It(Sword);
        var character = With(It(Dagger), sword);
        var equipment = new FakeEquipment(Table(), []);

        WeaponAndArmorEquipper.Equip(character, Table(), null, equipment);

        Assert.Same(sword, equipment.Equipped(0));
        Assert.Contains("print", equipment.Log);
    }

    [Fact]
    public void ReadiesTheBestShieldToo()
    {
        var shield = It(Shield, plus: 1);
        var character = With(It(Sword), It(Shield), shield);
        var equipment = new FakeEquipment(Table(), []);

        WeaponAndArmorEquipper.Equip(character, Table(), null, equipment);

        Assert.Same(shield, equipment.Equipped(1));
        Assert.Equal(2, equipment.HandsEquipped);
    }

    [Fact]
    public void ACursedWeaponStaysReady()
    {
        var cursed = It(Dagger, equipped: true, cursed: true);
        var character = With(cursed, It(Sword));
        var equipment = new FakeEquipment(Table(), [cursed]);

        WeaponAndArmorEquipper.Equip(character, Table(), null, equipment);

        Assert.Same(cursed, equipment.Equipped(0));
        Assert.DoesNotContain("toggle 2", equipment.Log);
    }

    [Fact]
    public void AWeaponAlreadyReadyIsNotToggled()
    {
        var sword = It(Sword, equipped: true);
        var character = With(sword);
        var equipment = new FakeEquipment(Table(), [sword]);

        WeaponAndArmorEquipper.Equip(character, Table(), null, equipment);

        Assert.DoesNotContain("toggle 2", equipment.Log);
        Assert.Same(sword, equipment.Equipped(0));
    }

    // Lines 686-690: a launcher wins over melee only while no enemy is beside the creature.
    [Fact]
    public void ABowIsChosenWhenNoEnemyIsAdjacent()
    {
        var bow = It(Bow);
        var character = With(It(Sword), bow, It(Arrows, equipped: true));
        var arrows = character.Items[2];
        var equipment = new FakeEquipment(Table(), [arrows], adjacent: 0);

        WeaponAndArmorEquipper.Equip(character, Table(), null, equipment);

        Assert.Same(bow, equipment.Equipped(0));
    }

    [Fact]
    public void TheSwordIsChosenWhenAnEnemyIsAdjacent()
    {
        var sword = It(Sword);
        var character = With(sword, It(Bow), It(Arrows, equipped: true));
        var equipment = new FakeEquipment(Table(), [character.Items[2]], adjacent: 1);

        WeaponAndArmorEquipper.Equip(character, Table(), null, equipment);

        Assert.Same(sword, equipment.Equipped(0));
    }

    [Fact]
    public void ABowNeedsAmmunition()
    {
        var sword = It(Sword);
        var character = With(sword, It(Bow));
        var equipment = new FakeEquipment(Table(), [], adjacent: 0);

        WeaponAndArmorEquipper.Equip(character, Table(), null, equipment);

        Assert.Same(sword, equipment.Equipped(0));
    }

    // Lines 700-714: three hands in use unready the shield when it is not cursed.
    [Fact]
    public void TooManyHandsUnreadyTheShield()
    {
        var shield = It(Shield, equipped: true);
        var bow = It(Bow);
        var arrows = It(Arrows, equipped: true);
        var character = With(shield, bow, arrows);
        var equipment = new FakeEquipment(Table(), [shield, arrows]);

        WeaponAndArmorEquipper.Equip(character, Table(), null, equipment);

        Assert.Same(bow, equipment.Equipped(0));
        Assert.Null(equipment.Equipped(1));
    }
}
