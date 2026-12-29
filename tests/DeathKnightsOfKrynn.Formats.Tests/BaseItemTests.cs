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

// Expectations come from types.pas (DKK) lines 255-278 (TBaseItem) and combatai.pas lines 583-601 (CalcWeaponPriority).
public sealed class BaseItemTests
{
    private static BaseItemTable Table(byte type, BaseItem item)
    {
        var items = new BaseItem[type + 1];
        items[type] = item;
        return new BaseItemTable(items);
    }

    private static byte Score(BaseItemTable table, DeathKnightsCharacter wielder, Item item, DeathKnightsCharacter? target) =>
        WeaponAndArmorRules.WeaponScore(
            WeaponAndArmorEquipper.Describe(table, item),
            wielder.Combat.HandsEquipped,
            (byte)wielder.Identity.Alignment,
            target is { Combat.LevelUndead: > 0 },
            holyWaterType: 54);

    private static Item Weapon(byte type, sbyte plus = 0, byte special = 0, byte effect = 0, bool cursed = false) =>
        new("Sword", type, [0, 0, 0], plus, 0, true, 0, cursed, 0, 1, 0, 0, effect, special, null);

    private static DeathKnightsCharacter Wielder(byte handsEquipped = 0, sbyte alignment = 0)
    {
        var character = CombatRollsTests.Character(saves: 10);
        return character.With(_w => {
            _w.Identity = character.Identity.With(_w => { _w.Alignment = alignment; });
            _w.Combat = character.Combat.With(_w => { _w.HandsEquipped = handsEquipped; });
         });
    }

    private static DeathKnightsCharacter Foe(sbyte levelUndead)
    {
        var character = CombatRollsTests.Character(saves: 10);
        return character.With(_w => { _w.Combat = character.Combat.With(_w => { _w.LevelUndead = levelUndead; }); });
    }

    private static BaseItem Sword(byte hands = 1, byte rolls = 1, byte dice = 8, byte modifier = 0, byte rate = 0, byte flags = 0) =>
        new(0, hands, 0, 0, 0, rate, 0, 0, 0, rolls, dice, modifier, 1, 0xFF, flags, 0);

    // Line 593: the dice are multiplied; line 599 adds 3 for a weapon that takes one hand.
    [Fact]
    public void ABasicWeaponScoresItsDiceAndTheOneHandBonus()
    {
        var table = Table(10, Sword(hands: 1, rolls: 2, dice: 6));

        Assert.Equal(2 * 6 + 3, Score(table, Wielder(), Weapon(10), null));
    }

    [Fact]
    public void ATwoHandedWeaponGetsNoBonus()
    {
        var table = Table(10, Sword(hands: 2, rolls: 1, dice: 10));

        Assert.Equal(10, Score(table, Wielder(), Weapon(10), null));
    }

    // Lines 594-595: 8 for each plus.
    [Fact]
    public void EachPlusIsWorthEight()
    {
        var table = Table(10, Sword(hands: 2, rolls: 1, dice: 4));

        Assert.Equal(4 + 16, Score(table, Wielder(), Weapon(10, plus: 2), null));
        Assert.Equal(4, Score(table, Wielder(), Weapon(10, plus: -2), null));
    }

    // Lines 596-597: 2 for each point of a positive damage bonus; a negative one counts for nothing.
    [Theory]
    [InlineData(3, 4 + 6)]
    [InlineData(255, 4)]   // -1 as a signed byte
    public void ADamageBonusIsWorthTwoAPoint(int modifier, int expected)
    {
        var table = Table(10, Sword(hands: 2, rolls: 1, dice: 4, modifier: (byte)modifier));

        Assert.Equal(expected, Score(table, Wielder(), Weapon(10), null));
    }

    // Lines 598-599: holy water is worth 8 against an undead target, then the hand bonus applies as usual.
    [Theory]
    [InlineData(1, 8 + 3)]
    [InlineData(0, 1 + 3)]
    public void HolyWaterIsWorthEightAgainstTheUndead(int levelUndead, int expected)
    {
        var table = Table(54, Sword(hands: 1, rolls: 1, dice: 1));

        Assert.Equal(expected, Score(table, Wielder(), Weapon(54), Foe((sbyte)levelUndead)));
    }

    [Fact]
    public void HolyWaterWithNoTargetIsOrdinary()
    {
        var table = Table(54, Sword(hands: 1, rolls: 1, dice: 1));

        Assert.Equal(1 + 3, Score(table, Wielder(), Weapon(54), null));
    }

    // Line 600: a launcher adds 2 for each shot beyond the first; a rate of 0 takes 2 away (the Byte wraps).
    [Theory]
    [InlineData(3, 4 + 4)]
    [InlineData(1, 4)]
    [InlineData(0, 4 - 2)]
    public void ALauncherAddsTwoForEachExtraShot(int rate, int expected)
    {
        var table = Table(10, Sword(hands: 2, rolls: 1, dice: 4, rate: (byte)rate, flags: 0x08));

        Assert.Equal(expected, Score(table, Wielder(), Weapon(10), null));
    }

    [Fact]
    public void TheRateOfFireCountsOnlyForALauncher()
    {
        var table = Table(10, Sword(hands: 2, rolls: 1, dice: 4, rate: 3, flags: 0x07));

        Assert.Equal(4, Score(table, Wielder(), Weapon(10), null));
    }

    // Lines 601: more than three hands in all scores nothing.
    [Theory]
    [InlineData(2, 1, true)]    // 2 + 1 = 3 is allowed
    [InlineData(2, 2, false)]
    [InlineData(1, 3, false)]
    public void TooManyHandsScoreNothing(int hands, int handsEquipped, bool scores)
    {
        var table = Table(10, Sword(hands: (byte)hands, rolls: 1, dice: 8));

        Assert.Equal(scores, Score(table, Wielder((byte)handsEquipped), Weapon(10), null) > 0);
    }

    // Line 602: an aligned weapon (special $84) works only for the alignment in the low nibble of its effect byte.
    [Theory]
    [InlineData(2, 2, true)]
    [InlineData(2, 3, false)]
    public void AnAlignedWeaponNeedsItsAlignment(int itemAlignment, int wielderAlignment, bool scores)
    {
        var table = Table(10, Sword());

        var score = Score(table, Wielder(alignment: (sbyte)wielderAlignment), Weapon(10, special: 0x84, effect: (byte)(0x30 | itemAlignment)), null);

        Assert.Equal(scores, score > 0);
    }

    [Fact]
    public void ASpecialOtherThanAlignedIgnoresAlignment()
    {
        var table = Table(10, Sword());

        Assert.True(Score(table, Wielder(alignment: 5), Weapon(10, special: 0x80, effect: 0x02), null) > 0);
    }

    // Lines 603-604: the Javelin of Lightning and a cursed weapon score nothing.
    [Fact]
    public void TheJavelinOfLightningAndACursedWeaponScoreNothing()
    {
        var table = Table(10, Sword());

        Assert.Equal(0, Score(table, Wielder(), Weapon(10, effect: 83), null));
        Assert.Equal(0, Score(table, Wielder(), Weapon(10, cursed: true), null));
    }

    // The score is a Byte: a large product wraps (20 * 20 = 400 = 144 + 256).
    [Fact]
    public void TheScoreWrapsAsAByteDoes()
    {
        var table = Table(10, Sword(hands: 2, rolls: 20, dice: 20));

        Assert.Equal(144, Score(table, Wielder(), Weapon(10), null));
    }
}
