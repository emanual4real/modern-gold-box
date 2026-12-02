using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class StartingMoneyServiceTests
{
    [Fact]
    public void UsesClassDiceThenAveragesAndAddsTwentyPercent()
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

        Assert.Equal(72, result.Steel);
        Assert.Equal(result, character.Money);
    }

    [Fact]
    public void KnightRollOverwritesEarlierClassesBeforeAveraging()
    {
        var character = CreateCharacter();
        character.Progression.SetClassLevel(2, 1);
        character.Progression.SetClassLevel(7, 1);

        var result = new StartingMoneyService().Initialize(
            character,
            new SequenceRandom(1, 1, 1, 1, 1, 4));

        Assert.Equal(12, result.Steel);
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

        Assert.Equal(new Money(0, 0, 0, 0, 12, 4, 3), result);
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
