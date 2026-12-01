using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Exploration;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class BashDoorCommandTests
{
    [Fact]
    public void UsesExceptionalStrengthForHeldBarrier()
    {
        var weak = CreateCharacter(1, 17, 100);
        var strong = CreateCharacter(2, 18, 100);
        var command = new BashDoorCommand(new FixedRandom(2));

        var result = command.Execute(new([weak, strong]), heldBarrier: true);

        Assert.True(result.Opened);
        Assert.Equal(strong.Identity.Id, result.SuccessfulCharacter);
        Assert.Equal([2], result.Rolls);
    }

    [Fact]
    public void StrengthTwentyFiveAutomaticallyOpens()
    {
        var command = new BashDoorCommand(new FixedRandom(100));

        var result = command.Execute(
            new([CreateCharacter(1, 25, 0)]),
            heldBarrier: false);

        Assert.True(result.Opened);
        Assert.Empty(result.Rolls);
    }

    [Fact]
    public void UnsupportedHeldStrengthConsumesNoRoll()
    {
        var command = new BashDoorCommand(new FixedRandom(1));

        var result = command.Execute(
            new([CreateCharacter(1, 10, 0)]),
            heldBarrier: true);

        Assert.False(result.Opened);
        Assert.Empty(result.Rolls);
    }

    private static Character CreateCharacter(
        int id,
        byte strength,
        byte exceptionalStrength)
    {
        var character = new Character(
            new CharacterIdentity(
                new(id),
                $"Member {id}",
                Race.Human,
                CharacterClass.Fighter,
                0,
                0),
            new(),
            new())
        {
            Progression = new()
            {
                ExceptionalStrength = exceptionalStrength,
            },
        };
        character.Abilities[Ability.Strength] = new(
            strength,
            strength);
        return character;
    }

    private sealed class FixedRandom(int value) : IRandom
    {
        public int Next(
            int minimumInclusive,
            int maximumInclusive) =>
            Math.Clamp(value, minimumInclusive, maximumInclusive);
    }
}
