using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class StartingMoneyServiceTests
{
    // chargen.pas:747-771 rolls each class's dice and chargen.pas:775 adds
    // 20 percent. Druid and Paladin have no case, so they roll nothing.
    [Theory]
    [InlineData(0, 3, 1, 3)]
    [InlineData(0, 3, 6, 21)]
    [InlineData(1, 0, 0, 0)]
    [InlineData(2, 5, 1, 6)]
    [InlineData(2, 5, 4, 24)]
    [InlineData(3, 0, 0, 0)]
    [InlineData(4, 5, 1, 6)]
    [InlineData(4, 5, 4, 24)]
    [InlineData(5, 2, 1, 2)]
    [InlineData(5, 2, 4, 9)]
    [InlineData(6, 2, 1, 2)]
    [InlineData(6, 2, 6, 14)]
    [InlineData(7, 1, 1, 1)]
    [InlineData(7, 1, 4, 4)]
    public void RollsClassDiceAndAddsTwentyPercent(
        int classIndex,
        int dice,
        int face,
        int expectedSteel)
    {
        var character = CreateCharacter();
        character.Progression.SetClassLevel(classIndex, 1);
        var random = new SequenceRandom(
            Enumerable.Repeat(face, dice).ToArray());

        var result = new StartingMoneyService().Initialize(
            character,
            random);

        Assert.Equal(expectedSteel, result.Steel);
        Assert.Equal(result, character.Money);
        Assert.Equal(dice, random.Consumed);
    }

    // SOURCE DEFECT: chargen.pas:774 never averages or multiplies by five
    // because its loop counter always ends at Knight. Cleric 3d6 = 12 and
    // Fighter 5d4 = 12 give 24 + 24 * 20 div 100 = 28.
    [Fact]
    public void SumsMultiClassDiceWithoutAveraging()
    {
        var character = CreateCharacter();
        character.Progression.SetClassLevel(0, 1);
        character.Progression.SetClassLevel(2, 1);
        var random = new SequenceRandom(
            3, 4, 5,
            2, 3, 4, 1, 2);

        var result = new StartingMoneyService().Initialize(
            character,
            random);

        Assert.Equal(28, result.Steel);
    }

    // chargen.pas:748 assigns the Knight roll instead of adding it.
    [Fact]
    public void KnightRollReplacesEarlierClassTotal()
    {
        var character = CreateCharacter();
        character.Progression.SetClassLevel(2, 1);
        character.Progression.SetClassLevel(7, 1);

        var result = new StartingMoneyService().Initialize(
            character,
            new SequenceRandom(1, 1, 1, 1, 1, 4));

        Assert.Equal(4, result.Steel);
    }

    [Fact]
    public void PreservesGemsAndJewelry()
    {
        var character = CreateCharacter();
        character.Progression.SetClassLevel(6, 1);
        character.Money = new(9, 8, 7, 6, 5, 4, 3);

        var result = new StartingMoneyService().Initialize(
            character,
            new SequenceRandom(1, 1));

        Assert.Equal(new Money(0, 0, 0, 0, 2, 4, 3), result);
    }

    [Fact]
    public void RequiresAtLeastOneClass()
    {
        Assert.Throws<InvalidOperationException>(
            () => new StartingMoneyService().Initialize(
                CreateCharacter(),
                new SequenceRandom()));
    }

    private static Character CreateCharacter() =>
        new(
            new(
                new(1),
                "Newcomer",
                Race.Human,
                CharacterClass.Fighter,
                0,
                0),
            new(),
            new());

    private sealed class SequenceRandom(
        params int[] values) : IRandom
    {
        private int index;

        public int Consumed => index;

        public int Next(int minimumInclusive, int maximumInclusive)
        {
            Assert.InRange(
                values[index],
                minimumInclusive,
                maximumInclusive);
            return values[index++];
        }
    }
}
