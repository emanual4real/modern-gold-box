using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Exploration;
using ChampionsOfKrynn.Formats.Scripting;

namespace ChampionsOfKrynn.Formats.Maps;

public sealed class ExplorationLoopCoordinator
{
    private readonly ExplorationDoorCommandService doors;
    private readonly ExplorationMoveCommandService movement;
    private readonly EclScriptCoordinator scripts;

    public ExplorationLoopCoordinator(
        ExplorationDoorCommandService doors,
        ExplorationMoveCommandService movement,
        EclScriptCoordinator scripts)
    {
        this.doors = doors ?? throw new ArgumentNullException(nameof(doors));
        this.movement = movement ??
            throw new ArgumentNullException(nameof(movement));
        this.scripts = scripts ??
            throw new ArgumentNullException(nameof(scripts));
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
            return new(decision);
        }

        DoorActionResult? door = null;
        if (decision.Disposition ==
            MovementDisposition.LockedDoor)
        {
            if (doorAction is null)
            {
                return new(decision);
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
                return new(decision, Door: door);
            }
        }

        var move = movement.MoveForward(searching);
        EclCoordinatorResult? search = null;
        if (searchScript is not null)
        {
            var session = movement.StartSearch(searchScript);
            search = scripts.Run(session);
            movement.CompleteSearch(search);
        }

        return new(decision, move, door, search);
    }
}
