using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class SavingThrowServiceTests
{
    [Fact]
    public void NaturalOneAlwaysFails()
    {
        var result = new SavingThrowService(new FixedRandom(1))
            .Roll(CreateCharacter(), 0);

        Assert.False(result.Saved);
    }

    [Fact]
    public void NaturalTwentyAlwaysSucceeds()
    {
        var result = new SavingThrowService(new FixedRandom(20))
            .Roll(CreateCharacter(), 0);

        Assert.True(result.Saved);
    }

    [Fact]
    public void AppliesSaveBonusModifierAndThreshold()
    {
        var character = CreateCharacter();
        character.SavingThrows.Bonus = 2;
        character.SavingThrows.Set(2, 12);

        var result = new SavingThrowService(new FixedRandom(8))
            .Roll(character, 2, 2);

        Assert.True(result.Saved);
        Assert.Equal(12, result.AdjustedRoll);
    }

    private static Character CreateCharacter() =>
        new(
            new CharacterIdentity(new(1), "Saver", Race.Human, CharacterClass.Fighter, 0, 0),
            new(),
            new());

    private sealed class FixedRandom(int value) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(value, minimumInclusive, maximumInclusive);
    }
}
