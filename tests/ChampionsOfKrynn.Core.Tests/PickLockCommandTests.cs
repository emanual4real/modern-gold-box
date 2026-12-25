using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Exploration;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class PickLockCommandTests
{
    [Fact]
    public void FirstOkayMemberAtOrBelowOpenLocksSkillSucceeds()
    {
        var first = CreateCharacter(1, 25, CreatureStatus.Okay);
        var second = CreateCharacter(2, 90, CreatureStatus.Okay);
        var command = new PickLockCommand(
            new SequenceRandom(26, 50));

        var result = command.Execute(new([first, second]));

        Assert.True(result.Opened);
        Assert.Equal(second.Identity.Id, result.SuccessfulCharacter);
        Assert.Equal([26, 50], result.Rolls);
    }

    [Fact]
    public void NonOkayMemberDoesNotOpenDoorEvenAfterSuccessfulRoll()
    {
        var unconscious = CreateCharacter(
            1,
            100,
            CreatureStatus.Unconscious);
        var okay = CreateCharacter(2, 1, CreatureStatus.Okay);
        var command = new PickLockCommand(
            new SequenceRandom(1, 1));

        var result = command.Execute(new([unconscious, okay]));

        Assert.True(result.Opened);
        Assert.Equal(okay.Identity.Id, result.SuccessfulCharacter);
        Assert.Equal([1, 1], result.Rolls);
    }

    [Fact]
    public void ReturnsFalseAfterEveryMemberFails()
    {
        var command = new PickLockCommand(
            new SequenceRandom(100, 100));

        var result = command.Execute(new([
            CreateCharacter(1, 50, CreatureStatus.Okay),
            CreateCharacter(2, 50, CreatureStatus.Okay),
        ]));

        Assert.False(result.Opened);
        Assert.Null(result.SuccessfulCharacter);
        Assert.Equal([100, 100], result.Rolls);
    }

    private static Character CreateCharacter(
        int id,
        byte openLocks,
        CreatureStatus status)
    {
        var character = new Character(
            new CharacterIdentity(
                new(id),
                $"Member {id}",
                Race.Human,
                CharacterClass.Thief,
                0,
                0),
            new(),
            new())
        {
            Status = status,
        };
        character.Runtime.SetThiefSkill(1, openLocks);
        return character;
    }

    private sealed class SequenceRandom(
        params int[] values) : IRandom
    {
        private int index;

        public int Next(
            int minimumInclusive,
            int maximumInclusive) =>
            Math.Clamp(
                values[index++],
                minimumInclusive,
                maximumInclusive);
    }
}
