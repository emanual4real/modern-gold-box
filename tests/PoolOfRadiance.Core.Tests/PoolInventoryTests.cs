using PoolOfRadiance.Core.Combat;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Items;
using PoolOfRadiance.Core.Characters;
using PoolOfRadiance.Core.Items;

namespace PoolOfRadiance.Core.Tests;

// Expectations come from OVL19.PAS:547-736 and 1149-1170, and RES12.PAS:417-471 and 649-766. Joining across weights is the
// user's decision of 2026-12-27.
public sealed class PoolInventoryTests
{
    private const byte Sword = 1, Bow = 2, Ring = 3;

    // Slot, hands and class mask of types 0 to 3: a sword, a two-handed bow and a ring.
    private static BaseItemTable Table() => new(
    [
        default,
        Base(slot: 0, hands: 1), Base(slot: 0, hands: 2), Base(slot: 9, hands: 0),
    ]);

    private static BaseItem Base(byte slot, byte hands) => new(slot, hands, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 8, 0, 0);

    private static Item Thing(
        byte type, byte[]? names = null, byte quantity = 0, ushort weight = 10, bool cursed = false, byte hidden = 0) =>
        new("", type, names ?? [36, 0, 0], 0, 0, false, hidden, cursed, weight, quantity, 0, 0, 0, 0, null);

    private static PoolCharacter Fighter(params Item[] items)
    {
        var character = new PoolCharacter { ItemBits = 8 };
        character.Abilities[(int)Ability.Strength] = 10;
        character.Items.AddRange(items);
        return character;
    }

    private static PoolReadyRefusal Ready(PoolCharacter character, int item) =>
        PoolInventory.ToggleReady(character, character.Items[item], Table()).Refusal;

    [Fact]
    public void AnItemIsReadiedAndPutAwayUnlessCursed()
    {
        var character = Fighter(Thing(Sword), Thing(Ring, cursed: true));

        Assert.Equal(PoolReadyRefusal.None, Ready(character, 0));
        Assert.Equal(PoolReadyRefusal.None, Ready(character, 0));
        Assert.False(character.Items[0].Equipped);
        Assert.Equal(PoolReadyRefusal.None, Ready(character, 1));
        Assert.Equal(PoolReadyRefusal.Cursed, Ready(character, 1));
    }

    // The later failure wins: a full slot replaces full hands, and the class replaces both.
    [Fact]
    public void TheLastFailedTestIsTheReason()
    {
        var character = Fighter(Thing(Sword), Thing(Bow), Thing(Sword));
        Ready(character, 0);

        var (refusal, occupant) = PoolInventory.ToggleReady(character, character.Items[1], Table());
        Assert.Equal(PoolReadyRefusal.SlotOccupied, refusal);
        Assert.Same(character.Items[0], occupant);
        character.ItemBits = 1;
        Assert.Equal(PoolReadyRefusal.WrongClass, Ready(character, 2));
    }

    // The added ranger (decided 2026-12-27) uses what a fighter does: ITEMS has no mask with its bit, 128.
    [Fact]
    public void ARangerUsesWhatAFighterDoes()
    {
        var character = Fighter(Thing(Sword));
        character.ItemBits = 128;
        Assert.Equal(PoolReadyRefusal.WrongClass, Ready(character, 0));

        character.ClassLevels[(int)CharacterClass.Ranger] = 1;
        Assert.Equal(PoolReadyRefusal.None, Ready(character, 0));
    }

    [Fact]
    public void TwoRingsMayBeWornAndAThirdMayNot()
    {
        var character = Fighter(Thing(Ring), Thing(Ring), Thing(Ring));

        Assert.Equal(PoolReadyRefusal.None, Ready(character, 0));
        Assert.Equal(PoolReadyRefusal.None, Ready(character, 1));
        Assert.Equal(PoolReadyRefusal.SlotOccupied, Ready(character, 2));
    }

    [Fact]
    public void WeightCountsStacksAndCoinsAndABagOfHoldingTakesUpTo5000()
    {
        var character = Fighter(Thing(Sword, quantity: 3, weight: 100), Thing(Ring, names: [0xBA, 0, 0], weight: 50));
        character.Coins[(int)CoinKind.Gold] = 6000;
        Assert.Equal(6350, PoolInventory.CarriedWeight(character));

        character.Items[1].Equipped = true;

        Assert.Equal(1350, PoolInventory.CarriedWeight(character));
    }

    // Strength 10 allows nothing beyond the 1500.
    [Fact]
    public void TooMuchWeightOrTooManyItemsCannotBeCarried()
    {
        var character = Fighter();

        Assert.False(PoolInventory.CannotCarry(character, Thing(Sword, weight: 1500)));
        Assert.True(PoolInventory.CannotCarry(character, Thing(Sword, weight: 1501)));
        character.Items.AddRange(Enumerable.Range(0, 16).Select(_ => Thing(Sword, weight: 0)));
        Assert.True(PoolInventory.CannotCarry(character, Thing(Sword, weight: 0)));
    }

    [Fact]
    public void AStackIsHalvedAndStacksOfAnyWeightAreJoined()
    {
        var character = Fighter(Thing(Sword, quantity: 5), Thing(Sword, quantity: 1, weight: 11));

        Assert.True(PoolInventory.Halve(character, character.Items[0]));
        Assert.Equal([3, 2, 1], character.Items.Select(item => (int)item.Quantity));
        PoolInventory.Join(character, character.Items[0]);
        Assert.Equal((6, 10), (Assert.Single(character.Items).Quantity, character.Items[0].Weight));
        character.Items[0].Quantity = 1;
        Assert.False(PoolInventory.Halve(character, character.Items[0]));
    }

    // RES12.PAS:417-471: the third name part first, hidden parts left out, one plural.
    [Theory]
    [InlineData(0, 0, " No   Long Sword ")]
    [InlineData(0, 2, " No   2 Long Swords ")]
    [InlineData(4, 0, " No   +1 ")]
    public void ANameIsBuiltFromItsParts(byte hidden, byte quantity, string text)
    {
        var item = Thing(Sword, names: [hidden == 4 ? (byte)162 : (byte)36, 0, hidden == 4 ? (byte)36 : (byte)0],
            quantity: quantity, hidden: (byte)(hidden == 4 ? 1 : 0));

        Assert.Equal(text, PoolItemNames.Build(item, readiedColumn: true, detectMagic: false));
    }

    // RES12.PAS:435-447: with affect 5 on anyone listed, a magic or cursed item is marked.
    [Fact]
    public void DetectMagicOnAnyMemberMarksMagicItems()
    {
        var caster = new PoolCharacter();
        var item = Thing(Sword, names: [36, 0, 0]);
        item.Plus = 1;
        Assert.False(PoolItemNames.DetectsMagic([new PoolCharacter(), caster]));

        caster.Effects.Add(new Effect(PoolEffectTables.Id(5), 10, 0, 0));

        Assert.True(PoolItemNames.DetectsMagic([new PoolCharacter(), caster]));
        Assert.Equal("* Long Sword ", PoolItemNames.Build(item, readiedColumn: false, detectMagic: true));
    }
}
