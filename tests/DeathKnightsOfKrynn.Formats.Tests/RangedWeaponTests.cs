using ModernGoldBox.Core.Items;
using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;
using DeathKnightsOfKrynn.Core.Items;
using Xunit;

namespace DeathKnightsOfKrynn.Formats.Tests;

// Expectations come from charhlp.pas (DKK): RecalcStats 709-745, HasRangedWeapon 1583-1590, HasThrowableWeapon
// 1602-1610, FindDamagingRangedWeapon 1612-1633; and cbtacts.pas (DKK) RecalcAttacksLeft 565-598.
public sealed class RangedWeaponTests
{
    private const byte Dagger = 1;
    private const byte Bow = 2;
    private const byte Crossbow = 3;
    private const byte Spear = 4;
    private const byte Ring = 5;
    private const byte Arrows = 30;
    private const byte Quarrels = 12;
    private const byte Hoopak = 67;
    private const byte Sling = 7;
    private const byte Blowgun = 8;

    private static BaseItem Info(byte slot = 0, byte hands = 1, byte range = 0, byte flags = 0, byte rate = 0) =>
        new(slot, hands, 0, 0, 0, rate, 0, 0, 0, 1, 4, 0, range, 0xFF, flags, 0);

    private static BaseItemTable Table()
    {
        var items = new BaseItem[129];
        items[Dagger] = Info(hands: 1);
        items[Bow] = Info(hands: 2, range: 9, flags: 0x09, rate: 2);          // fires ammunition, arrows
        items[Crossbow] = Info(hands: 2, range: 9, flags: 0x88, rate: 1);     // fires ammunition, quarrels
        items[Spear] = Info(hands: 1, range: 3, flags: 0x14, rate: 1);         // thrown and throwable
        items[Ring] = Info(slot: 9, hands: 0);
        items[Arrows] = Info(slot: 8, hands: 0);
        items[Quarrels] = Info(slot: 8, hands: 0);
        items[Hoopak] = Info(hands: 1, range: 4, flags: 0);
        items[Sling] = Info(hands: 1, range: 6, flags: 0x0A, rate: 2);        // exactly $0A: no ammunition
        items[Blowgun] = Info(hands: 1, range: 6, flags: 0x10, rate: 1);      // thrown only
        return new BaseItemTable(items);
    }

    private static Item It(byte type, bool equipped = true, byte quantity = 0) =>
        new("Item", type, [0, 0, 0], 0, 0, equipped, 0, false, 0, quantity, 0, 0, 0, 0, null);

    private static DeathKnightsCharacter With(params Item[] items) =>
        CombatRollsTests.Character(saves: 10).With(_w => { _w.Items = items; });

    [Fact]
    public void EachItemTakesTheSlotOfItsKind()
    {
        var weapon = It(Dagger);
        var slots = DeathKnightsSlots.Of(With(weapon), Table());

        Assert.Same(weapon, slots[0]);
        Assert.Null(slots[1]);
        Assert.Equal(1, slots.HandsEquipped);
    }

    [Fact]
    public void ItemsThatAreNotEquippedAreIgnored()
    {
        var slots = DeathKnightsSlots.Of(With(It(Dagger, equipped: false)), Table());

        Assert.Null(slots[0]);
        Assert.Equal(0, slots.HandsEquipped);
    }

    // Lines 727-734: the first ring takes slot 9, the second slot 10, a third is not worn.
    [Fact]
    public void TheFirstTwoRingsTakeSlotsNineAndTen()
    {
        var first = It(Ring);
        var second = It(Ring);
        var third = It(Ring);
        var slots = DeathKnightsSlots.Of(With(first, second, third), Table());

        Assert.Same(first, slots[9]);
        Assert.Same(second, slots[10]);
    }

    // Lines 735-738: arrows and quarrels are also kept in slots 11 and 12.
    [Fact]
    public void ArrowsAndQuarrelsHaveTheirOwnSlots()
    {
        var arrows = It(Arrows, quantity: 5);
        var quarrels = It(Quarrels, quantity: 6);
        var slots = DeathKnightsSlots.Of(With(arrows, quarrels), Table());

        Assert.Same(arrows, slots[11]);
        Assert.Same(quarrels, slots[12]);
        Assert.Same(quarrels, slots[8]);   // both are slot 8 items; the later one is kept
    }

    // Lines 739-741: the hands add up.
    [Fact]
    public void TheHandsOfEverythingEquippedAreAdded()
    {
        var slots = DeathKnightsSlots.Of(With(It(Bow), It(Dagger)), Table());

        Assert.Equal(3, slots.HandsEquipped);
    }

    [Theory]
    [InlineData(Dagger, false)]
    [InlineData(Bow, true)]
    [InlineData(Hoopak, true)]
    public void ARangedWeaponHasARangeAboveOne(byte type, bool expected)
    {
        Assert.Equal(expected, RangedWeapons.HasRangedWeapon(With(It(type)), Table()));
    }

    [Fact]
    public void NoWeaponIsNotARangedWeapon()
    {
        Assert.False(RangedWeapons.HasRangedWeapon(With(), Table()));
        Assert.False(RangedWeapons.HasThrowableWeapon(With(), Table()));
    }

    // Lines 1602-1610: flags $14 in full, or the hoopak, and only for a ranged weapon.
    [Theory]
    [InlineData(Spear, true)]
    [InlineData(Hoopak, true)]
    [InlineData(Bow, false)]
    [InlineData(Blowgun, false)]   // $10 alone is not $14
    [InlineData(Dagger, false)]
    public void ASpearAndTheHoopakAreThrowable(byte type, bool expected)
    {
        Assert.Equal(expected, RangedWeapons.HasThrowableWeapon(With(It(type)), Table()));
    }

    // Lines 1612-1633.
    [Fact]
    public void AThrownWeaponIsItsOwnDamagingItem()
    {
        var spear = It(Spear);

        Assert.True(RangedWeapons.FindDamagingRangedWeapon(With(spear), Table(), out var selected));
        Assert.Same(spear, selected);
    }

    [Fact]
    public void ABowUsesTheReadiedArrows()
    {
        var arrows = It(Arrows, quantity: 5);

        Assert.True(RangedWeapons.FindDamagingRangedWeapon(With(It(Bow), arrows), Table(), out var selected));
        Assert.Same(arrows, selected);
    }

    [Fact]
    public void ACrossbowUsesTheReadiedQuarrels()
    {
        var quarrels = It(Quarrels, quantity: 5);

        Assert.True(RangedWeapons.FindDamagingRangedWeapon(With(It(Crossbow), quarrels), Table(), out var selected));
        Assert.Same(quarrels, selected);
    }

    [Fact]
    public void ABowWithNoArrowsFindsNothing()
    {
        Assert.False(RangedWeapons.FindDamagingRangedWeapon(With(It(Bow)), Table(), out var selected));
        Assert.Null(selected);
    }

    // Flags exactly $0A: the weapon needs no ammunition, so it counts as found with nothing selected.
    [Fact]
    public void AWeaponWithFlagsOfExactlyZeroAHasNoAmmunitionToFind()
    {
        Assert.True(RangedWeapons.FindDamagingRangedWeapon(With(It(Sling)), Table(), out var selected));
        Assert.Null(selected);
    }

    [Fact]
    public void NoWeaponFindsNothing()
    {
        Assert.False(RangedWeapons.FindDamagingRangedWeapon(With(), Table(), out var selected));
        Assert.Null(selected);
    }

    // RecalcAttacksLeft.
    private static RoundCreature Creature(byte attackRate, params Item[] items)
    {
        var character = With(items);
        return new(character.With(_w => { _w.Combat = character.Combat.With(_w => { _w.AttackRate = attackRate; }); }));
    }

    private static byte Plain(RoundCreature creature, byte rate) => rate;

    // Lines 575-584: with no ranged weapon the rate is the creature's attack rate, halved (odd rounds round up).
    [Theory]
    [InlineData(2, 0, 1)]
    [InlineData(3, 0, 1)]
    [InlineData(3, 1, 2)]
    public void AMeleeCreatureHalvesItsAttackRate(int rate, int round, int expected)
    {
        var creature = Creature((byte)rate, It(Dagger));
        AttackRates.RecalcAttacksLeft(creature, Table(), round, Plain);

        Assert.Equal(expected, creature.AttacksLeft1);
    }

    // Lines 577-581: a ranged weapon's rate of fire, at least 2.
    [Theory]
    [InlineData(Bow, 5, 1)]        // rate 2 -> 1 attack
    [InlineData(Crossbow, 5, 1)]   // rate 1 is raised to 2 -> 1 attack
    public void ARangedWeaponUsesItsRateOfFire(byte weapon, int quantity, int expected)
    {
        var ammunition = weapon == Bow ? It(Arrows, quantity: (byte)quantity) : It(Quarrels, quantity: (byte)quantity);
        var creature = Creature(9, It(weapon), ammunition);
        AttackRates.RecalcAttacksLeft(creature, Table(), 0, Plain);

        Assert.Equal(expected, creature.AttacksLeft1);
    }

    // Lines 589-595: a launcher never fires more shots than it has ammunition for.
    [Fact]
    public void ALauncherIsLimitedByItsAmmunition()
    {
        var creature = Creature(2, It(Bow), It(Arrows, quantity: 1));
        AttackRates.RecalcAttacksLeft(creature, Table(), 0, (_, _) => 8);   // an effect makes it 8 -> 4 attacks

        Assert.Equal(1, creature.AttacksLeft1);
    }

    [Fact]
    public void AnEmptyQuiverDoesNotLimitTheShots()
    {
        var creature = Creature(2, It(Bow), It(Arrows, quantity: 0));
        AttackRates.RecalcAttacksLeft(creature, Table(), 0, (_, _) => 8);

        Assert.Equal(4, creature.AttacksLeft1);
    }

    [Fact]
    public void AWeaponThatNeedsNoAmmunitionIsNotLimited()
    {
        var creature = Creature(2, It(Sling));
        AttackRates.RecalcAttacksLeft(creature, Table(), 0, (_, _) => 8);

        Assert.Equal(4, creature.AttacksLeft1);
    }

    // The effects see the rate and may change it.
    [Fact]
    public void TheMoveAttackRateEffectsAdjustTheRate()
    {
        var creature = Creature(2, It(Dagger));
        var seen = new List<int>();
        AttackRates.RecalcAttacksLeft(creature, Table(), 0, (_, rate) => { seen.Add(rate); return (byte)(rate * 2); });

        Assert.Equal([2], seen);
        Assert.Equal(2, creature.AttacksLeft1);
    }

    // Lines 596-598: after attacking, a creature keeps the lower of the new count and what it had.
    [Theory]
    [InlineData(true, 3, 1, 1)]
    [InlineData(true, 1, 3, 1)]
    [InlineData(false, 1, 3, 3)]   // not attacked: the new count replaces it
    public void ACreatureThatHasAttackedKeepsTheLowerCount(bool attacked, int previous, int fresh, int expected)
    {
        var creature = Creature((byte)(fresh * 2), It(Dagger));
        creature.AttacksLeft1 = (byte)previous;
        creature.Attacked = attacked;

        AttackRates.RecalcAttacksLeft(creature, Table(), 0, Plain);

        Assert.Equal(expected, creature.AttacksLeft1);
    }
}
