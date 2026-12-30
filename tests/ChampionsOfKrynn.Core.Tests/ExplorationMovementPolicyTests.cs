using ModernGoldBox.Core.Exploration;
using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Exploration;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class ExplorationMovementPolicyTests
{
    [Fact]
    public void MovementLockOverridesOpenBarrier()
    {
        var result = ExplorationMovementPolicy.Decide(
            new Party(),
            movementLock: 255,
            barrierType: 1,
            bashAllowed: true,
            pickAllowed: true,
            knockAllowed: true);

        Assert.Equal(MovementDisposition.Locked, result.Disposition);
    }

    [Fact]
    public void OpenBarrierReturnsMove()
    {
        var result = ExplorationMovementPolicy.Decide(
            new Party(),
            movementLock: 0,
            barrierType: 1,
            bashAllowed: false,
            pickAllowed: false,
            knockAllowed: false);

        Assert.Equal(MovementDisposition.Move, result.Disposition);
    }

    [Fact]
    public void LockedBarrierReturnsAvailableOptions()
    {
        var thief = new Character(
            new CharacterIdentity(
                new(1),
                "Thief",
                Race.Human,
                CharacterClass.Thief,
                0,
                0),
            new(),
            new());
        thief.Spells.SetMemorized(0, new(SpellKind.Knock));
        thief.Progression.SetClassLevel(6, 1);

        var result = ExplorationMovementPolicy.Decide(
            new([thief]),
            movementLock: 0,
            barrierType: 2,
            bashAllowed: true,
            pickAllowed: true,
            knockAllowed: true);

        Assert.Equal(
            MovementDisposition.LockedDoor,
            result.Disposition);
        Assert.True(result.DoorOptions?.Bash);
        Assert.True(result.DoorOptions?.Pick);
        Assert.True(result.DoorOptions?.Knock);
    }
}
