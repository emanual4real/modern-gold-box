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

            // explore.pas:ResolveMovement, lines 495-499 and 516-520: the
            // choice runs whatever the menu offered. MenuHorizontal returns
            // an extended key's scan code as the choice, so a key can reach
            // an action that is not on the menu (LockedDoorMenuSession).
            // At a held barrier (type 3) Pick only closes the choice
            // (line 518); the caller clears doorOpen[1].
            door = doorAction switch
            {
                DoorAction.Bash =>
                    doors.BashDoor(
                        party,
                        heldBarrier: decision.BarrierType == 3),
                DoorAction.Pick =>
                    decision.BarrierType == 3
                        ? new(false, null, [])
                        : doors.PickLock(party),
                DoorAction.Knock =>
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
        // explore.pas:ResolveMovement, lines 527-530: the overland branch
        // has no else, so moveLocked stays 255 (MapMainMenu clears it,
        // explore.pas:324).
        if (ExplorationMovementPolicy.IsMoveLock(movementLock))
        {
            return (movementLock, new(false, false));
        }

        return (
            movementLock,
            movement.MoveOverland(input));
    }
}
