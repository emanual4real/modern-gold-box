using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Exploration;
using ChampionsOfKrynn.Formats.Scripting;

namespace ChampionsOfKrynn.Formats.Maps;

public sealed class ExplorationLoopCoordinator
{
    private readonly ExplorationDoorCommandService doors;
    private readonly ExplorationMoveCommandService movement;
    private readonly EclScriptCoordinator scripts;
    private readonly Func<byte, EclScript?> eventScript;
    private readonly GbvmMemory? worldMemory;

    public ExplorationLoopCoordinator(
        ExplorationDoorCommandService doors,
        ExplorationMoveCommandService movement,
        EclScriptCoordinator scripts,
        Func<byte, EclScript?>? eventScript = null,
        GbvmMemory? worldMemory = null)
    {
        this.doors = doors ?? throw new ArgumentNullException(nameof(doors));
        this.movement = movement ??
            throw new ArgumentNullException(nameof(movement));
        this.scripts = scripts ??
            throw new ArgumentNullException(nameof(scripts));
        this.eventScript = eventScript ?? (_ => null);
        this.worldMemory = worldMemory;
    }

    public ExplorationLoopResult Resolve(
        Party party,
        byte movementLock,
        bool bashAllowed,
        bool pickAllowed,
        bool knockAllowed,
        bool searching,
        EclScript? searchScript = null,
        DoorAction? doorAction = null)
    {
        var decision = doors.DecideMovement(
            party,
            movementLock,
            bashAllowed,
            pickAllowed,
            knockAllowed);
        if (decision.Disposition is
            MovementDisposition.Locked)
        {
            return new(
                decision,
                MovementLock: ExplorationMovementPolicy.IsMoveLock(
                    movementLock)
                    ? (byte)0
                    : movementLock);
        }

        DoorActionResult? door = null;
        if (decision.Disposition ==
            MovementDisposition.LockedDoor)
        {
            if (doorAction is null)
            {
                return new(decision, MovementLock: movementLock);
            }

            door = doorAction switch
            {
                DoorAction.Bash when decision.DoorOptions is { Bash: true } =>
                    doors.BashDoor(
                        party,
                        heldBarrier: decision.BarrierType == 3),
                DoorAction.Pick when decision.DoorOptions is { Pick: true } =>
                    decision.BarrierType == 3
                        ? new(false, null, [])
                        : doors.PickLock(party),
                DoorAction.Knock when decision.DoorOptions is { Knock: true } =>
                    doors.Knock(party),
                _ => new(false, null, []),
            };
            if (!door.Opened)
            {
                return new(
                    decision,
                    Door: door,
                    MovementLock: movementLock);
            }
        }

        var move = movement.MoveForward(searching);
        EclCoordinatorResult? search = null;
        if (searchScript is not null)
        {
            var session = movement.StartSearch(searchScript, worldMemory);
            search = scripts.Run(session);
            movement.CompleteSearch(search);
        }

        EclCoordinatorResult? mapEvent = null;
        if (move.Event != 0 &&
            eventScript(move.Event) is { } eventSessionScript)
        {
            mapEvent = scripts.Run(new(
                eventSessionScript,
                EclEntryPoint.SearchLocation,
                worldMemory));
        }

        return new(
            decision,
            move,
            door,
            search,
            movementLock,
            mapEvent);
    }

    public (byte MovementLock, ExplorationInputResult Input)
        ResolveOverland(
            byte movementLock,
            ExplorationInput input)
    {
        if (ExplorationMovementPolicy.IsMoveLock(movementLock))
        {
            return (0, new(false, false));
        }

        return (
            movementLock,
            movement.MoveOverland(input));
    }
}
