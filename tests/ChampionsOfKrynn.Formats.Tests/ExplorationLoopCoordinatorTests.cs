using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Exploration;
using ChampionsOfKrynn.Formats.Maps;
using ChampionsOfKrynn.Formats.Scripting;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Formats.Tests;

public sealed class ExplorationLoopCoordinatorTests
{
    [Fact]
    public void ThreeDimensionalDirectionsMoveOrTurnAndFinishMenu()
    {
        var mapState = CreateMapState(barrier: 1);
        var clock = new GameClock();
        var movement = new ExplorationMoveCommandService(
            mapState,
            clock);
        movement.Enter3DMovementMode();

        var turned = movement.Move3D(
            ExplorationInput.Right,
            searching: false);
        Assert.True(turned.Input.Finished);
        Assert.Equal(MapFacing.East, mapState.Facing);
        Assert.Null(turned.Move);

        var moved = movement.Move3D(
            ExplorationInput.Up,
            searching: false);
        Assert.True(moved.Input.Finished);
        Assert.NotNull(moved.Move);
        Assert.True(moved.Move?.Moved);
        Assert.Equal(1, clock[GameClockUnit.Minute]);
    }

    [Fact]
    public void LockedThreeDimensionalMovementCancelsOnceAndResetsLock()
    {
        var mapState = CreateMapState(barrier: 1);
        var coordinator = new ExplorationLoopCoordinator(
            CreateDoorService(mapState),
            new(mapState, new GameClock()),
            new EclScriptCoordinator(
                new EclVirtualMachine(new FixedRandom()),
                new GameClock()));

        var result = coordinator.Resolve(
            new Party(),
            movementLock: 255,
            bashAllowed: true,
            pickAllowed: true,
            knockAllowed: true,
            searching: false);

        Assert.Equal(0, result.MovementLock);
        Assert.Null(result.Move);
    }

    [Fact]
    public void OverlandInputMovesAndAdvancesTwelveHours()
    {
        var clock = new GameClock();
        var overland = new OverlandMovementState(5, 5);
        var movement = new ExplorationMoveCommandService(
            CreateMapState(barrier: 1),
            clock,
            overland: overland);
        movement.EnterOverlandMovementMode();

        var coordinator = new ExplorationLoopCoordinator(
            CreateDoorService(CreateMapState(barrier: 1)),
            movement,
            new EclScriptCoordinator(
                new EclVirtualMachine(new FixedRandom()),
                new GameClock()));

        var result = coordinator.ResolveOverland(
            movementLock: 0,
            ExplorationInput.End);

        Assert.True(result.Input.Finished);
        Assert.True(result.Input.MovementRequested);
        Assert.Equal(4, result.Input.Move?.X);
        Assert.Equal(6, result.Input.Move?.Y);
        Assert.Equal(12, clock[GameClockUnit.Hour]);
    }

    [Fact]
    public void LockedOverlandMovementCancelsAndKeepsTheLock()
    {
        var overland = new OverlandMovementState(5, 5);
        var movement = new ExplorationMoveCommandService(
            CreateMapState(barrier: 1),
            new GameClock(),
            overland: overland);
        movement.EnterOverlandMovementMode();
        var coordinator = new ExplorationLoopCoordinator(
            CreateDoorService(CreateMapState(barrier: 1)),
            movement,
            new EclScriptCoordinator(
                new EclVirtualMachine(new FixedRandom()),
                new GameClock()));

        var result = coordinator.ResolveOverland(
            movementLock: 255,
            ExplorationInput.End);

        // explore.pas:ResolveMovement, lines 527-530: no else on the
        // overland, so moveLocked stays 255.
        Assert.Equal(255, result.MovementLock);
        Assert.False(result.Input.Finished);
        Assert.Null(result.Input.Move);
        Assert.Equal(5, overland.X);
        Assert.Equal(5, overland.Y);
    }

    [Fact]
    public void OpenMovementMovesAndRunsSearchScript()
    {
        var mapState = CreateMapState(barrier: 1);
        var move = new ExplorationMoveCommandService(
            mapState,
            new GameClock());
        var doors = CreateDoorService(mapState);
        var coordinator = new ExplorationLoopCoordinator(
            doors,
            move,
            new EclScriptCoordinator(
                new EclVirtualMachine(new FixedRandom()),
                new GameClock()));
        var code = new byte[21];
        var script = new EclScript(
            [0x8014, 0x8014, 0x8014, 0x8014, 0x8014],
            code,
            20);

        var result = coordinator.Resolve(
            new Party(),
            movementLock: 0,
            bashAllowed: true,
            pickAllowed: true,
            knockAllowed: true,
            searching: false,
            searchScript: script);

        Assert.True(result.Move?.Moved);
        Assert.True(result.Search?.Stopped);
        Assert.Equal(15, result.Move?.Y);
    }

    [Fact]
    public void HeldBarrierPickFailsWithoutOpeningOrMoving()
    {
        var mapState = CreateMapState(barrier: 3);
        var thief = CreateThief();
        thief.Runtime.SetThiefSkill(1, 100);
        var coordinator = new ExplorationLoopCoordinator(
            CreateDoorService(mapState),
            new(
                mapState,
                new GameClock()),
            new EclScriptCoordinator(
                new EclVirtualMachine(new FixedRandom()),
                new GameClock()));

        var result = coordinator.Resolve(
            new([thief]),
            movementLock: 0,
            bashAllowed: false,
            pickAllowed: true,
            knockAllowed: false,
            searching: false,
            doorAction: DoorAction.Pick);

        Assert.False(result.Door?.Opened);
        Assert.Null(result.Move);
        Assert.Equal(3, mapState.GetBarrierType());
    }

    [Fact]
    public void ChosenDoorActionRunsEvenWhenTheMenuDidNotOfferIt()
    {
        // explore.pas:ResolveMovement, lines 495-499: the choice is not
        // checked against menuText, so a scan code that reads as 'P'
        // (Down) runs PickLock with Pick closed and no thief.
        var mapState = CreateMapState(barrier: 2);
        var thief = CreateThief();
        thief.Runtime.SetThiefSkill(1, 100);
        var coordinator = new ExplorationLoopCoordinator(
            CreateDoorService(mapState),
            new(
                mapState,
                new GameClock()),
            new EclScriptCoordinator(
                new EclVirtualMachine(new FixedRandom()),
                new GameClock()));

        var result = coordinator.Resolve(
            new([thief]),
            movementLock: 0,
            bashAllowed: false,
            pickAllowed: false,
            knockAllowed: false,
            searching: false,
            doorAction: DoorAction.Pick);

        Assert.True(result.Door?.Opened);
        Assert.True(result.Move?.Moved);
    }

    private static ExplorationMapState CreateMapState(byte barrier)
    {
        var barriers = new byte[256];
        barriers[0] = barrier;
        var walls = new byte[256];
        walls[0] = 0xF0;
        return new(
            new GeoMap(
                walls,
                new byte[256],
                new byte[256],
                barriers),
            0,
            0,
            MapFacing.North);
    }

    private static ExplorationDoorCommandService CreateDoorService(
        ExplorationMapState state) =>
        new(
            new(new FixedRandom()),
            new(new FixedRandom()),
            new(),
            state);

    private static Character CreateThief()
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
        thief.Progression.SetClassLevel(6, 1);
        return thief;
    }

    private sealed class FixedRandom : IRandom
    {
        public int Next(
            int minimumInclusive,
            int maximumInclusive) =>
            minimumInclusive;
    }
}
