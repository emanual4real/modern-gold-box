using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Exploration;
using ChampionsOfKrynn.Formats.Maps;
using ChampionsOfKrynn.Formats.Scripting;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Presentation.Exploration;

public sealed class ExplorationSession
{
    private readonly Party party;
    private readonly GameClock clock;
    private readonly ExplorationMoveCommandService movement;
    private readonly ExplorationLoopCoordinator coordinator;
    private byte movementLock;
    private MovementDisposition lastDisposition =
        MovementDisposition.Move;

    public ExplorationSession(
        Party party,
        GameClock clock,
        GeoMap map,
        int startX,
        int startY,
        MapFacing facing,
        IRandom random)
    {
        this.party = party ??
            throw new ArgumentNullException(nameof(party));
        this.clock = clock ??
            throw new ArgumentNullException(nameof(clock));
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(random);
        Map = new(map, startX, startY, facing);
        movement = new(Map, clock);
        movement.Enter3DMovementMode();
        var doors = new ExplorationDoorCommandService(
            new PickLockCommand(random),
            new BashDoorCommand(random),
            new KnockCommand(),
            Map);
        var scripts = new EclScriptCoordinator(
            new EclVirtualMachine(random),
            clock);
        coordinator = new(doors, movement, scripts);
    }

    public ExplorationMapState Map { get; }

    public Party Party => party;

    public GameClock Clock => clock;

    public bool AutomapVisible { get; private set; }

    public bool Searching { get; private set; }

    public string Status { get; private set; } =
        "Use W/A/D to explore. M toggles the map.";

    public void Execute(ExplorationAction action)
    {
        switch (action)
        {
            case ExplorationAction.MoveForward:
                Move(null);
                return;
            case ExplorationAction.TurnLeft:
                movement.Move3D(
                    ExplorationInput.Left,
                    Searching);
                Status = $"Facing {Map.Facing}.";
                return;
            case ExplorationAction.TurnRight:
                movement.Move3D(
                    ExplorationInput.Right,
                    Searching);
                Status = $"Facing {Map.Facing}.";
                return;
            case ExplorationAction.TurnAround:
                movement.Move3D(
                    ExplorationInput.Down,
                    Searching);
                Status = $"Facing {Map.Facing}.";
                return;
            case ExplorationAction.ToggleAutomap:
                var automap = movement.ToggleAutomap(
                    AutomapVisible,
                    areaLocked: false,
                    string.Empty,
                    string.Empty);
                AutomapVisible = automap.AutomapEnabled;
                Status = AutomapVisible
                    ? "Automap displayed."
                    : "Local view displayed.";
                return;
            case ExplorationAction.ToggleSearch:
                Searching = movement.ToggleSearch();
                Status = Searching
                    ? "Searching while moving."
                    : "Searching stopped.";
                return;
            case ExplorationAction.Bash:
                Move(DoorAction.Bash);
                return;
            case ExplorationAction.Pick:
                Move(DoorAction.Pick);
                return;
            case ExplorationAction.Knock:
                Move(DoorAction.Knock);
                return;
            default:
                throw new ArgumentOutOfRangeException(
                    nameof(action),
                    action,
                    "Unknown exploration action.");
        }
    }

    private void Move(DoorAction? doorAction)
    {
        var result = coordinator.Resolve(
            party,
            movementLock,
            bashAllowed: true,
            pickAllowed: true,
            knockAllowed: true,
            Searching,
            doorAction: doorAction);
        movementLock = result.MovementLock;
        lastDisposition = result.Movement.Disposition;
        if (result.Door is { Opened: true })
        {
            Status = "The barrier opens.";
            return;
        }
        if (lastDisposition == MovementDisposition.LockedDoor)
        {
            Status = $"Barrier type {result.Movement.BarrierType}: B/P/K.";
            return;
        }
        if (lastDisposition == MovementDisposition.Locked)
        {
            Status = "The way is blocked.";
            return;
        }
        if (result.Move is { Moved: true } move)
        {
            Status = move.Event == 0
                ? $"Moved to {move.X},{move.Y}."
                : $"Event {move.Event} at {move.X},{move.Y}.";
            return;
        }

        Status = "No movement.";
    }
}
