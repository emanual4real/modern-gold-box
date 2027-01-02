using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Exploration;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class BashDoorCommandTests
{
    [Theory]
    [InlineData(false, 3, 0, 6, 1)]
    [InlineData(false, 8, 0, 6, 2)]
    [InlineData(false, 16, 0, 6, 3)]
    [InlineData(false, 18, 0, 6, 3)]
    [InlineData(false, 18, 50, 6, 3)]
    [InlineData(false, 18, 51, 6, 4)]
    [InlineData(false, 18, 99, 6, 4)]
    [InlineData(false, 18, 100, 6, 5)]
    [InlineData(false, 19, 0, 8, 7)]
    [InlineData(false, 20, 0, 8, 7)]
    [InlineData(false, 21, 0, 10, 9)]
    [InlineData(false, 22, 0, 12, 11)]
    [InlineData(false, 23, 0, 12, 11)]
    [InlineData(false, 24, 0, 20, 19)]
    [InlineData(true, 18, 91, 6, 1)]
    [InlineData(true, 18, 100, 6, 2)]
    [InlineData(true, 19, 0, 6, 3)]
    [InlineData(true, 20, 0, 6, 3)]
    [InlineData(true, 21, 0, 6, 4)]
    [InlineData(true, 22, 0, 6, 4)]
    [InlineData(true, 23, 0, 6, 5)]
    [InlineData(true, 24, 0, 8, 7)]
    public void StrengthTableSucceedsAtPascalMaximum(
        bool heldBarrier,
        byte strength,
        byte exceptionalStrength,
        int expectedSides,
        int successfulRoll)
    {
        var random = new CapturingRandom(successfulRoll);
        var command = new BashDoorCommand(random);

        var result = command.Execute(
            new(
            [
                CreateCharacter(
                    1,
                    strength,
                    exceptionalStrength),
            ]),
            heldBarrier);

        Assert.True(result.Opened);
        Assert.Equal(
            new[] { successfulRoll },
            result.Rolls);
        Assert.Equal(
            expectedSides,
            random.MaximumInclusive);
        var failingRoll = successfulRoll + 1;
        Assert.InRange(
            failingRoll,
            1,
            expectedSides);
        var failure = new BashDoorCommand(
            new FixedRandom(failingRoll)).Execute(
                new(
                [
                    CreateCharacter(
                        1,
                        strength,
                        exceptionalStrength),
                ]),
                heldBarrier);
        Assert.False(failure.Opened);
    }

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

    [Theory]
    // explore.pas:BashDoor, lines 119 and 127: at a held barrier a member
    // below 18/91 sets doorOpen[0] := 0, even when a later member opens
    // it. A plain door has no such branch (lines 130-145).
    [InlineData(true, 17, 0, true)]
    [InlineData(true, 18, 90, true)]
    [InlineData(true, 18, 91, false)]
    [InlineData(false, 10, 0, false)]
    public void WeakMemberAtAHeldBarrierClosesTheBashChoice(
        bool heldBarrier,
        byte strength,
        byte exceptionalStrength,
        bool clears)
    {
        var result = new BashDoorCommand(new FixedRandom(6)).Execute(
            new(
            [
                CreateCharacter(1, strength, exceptionalStrength),
                CreateCharacter(2, 25, 0),
            ]),
            heldBarrier);

        Assert.True(result.Opened);
        Assert.Equal(clears, result.ClearsBashChoice);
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

    private sealed class CapturingRandom(int value) : IRandom
    {
        public int MaximumInclusive { get; private set; }

        public int Next(
            int minimumInclusive,
            int maximumInclusive)
        {
            MaximumInclusive = maximumInclusive;
            return Math.Clamp(
                value,
                minimumInclusive,
                maximumInclusive);
        }
    }
}
