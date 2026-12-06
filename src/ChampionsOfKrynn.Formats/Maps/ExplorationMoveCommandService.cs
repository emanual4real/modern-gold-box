using ChampionsOfKrynn.Core.Exploration;
using ModernGoldBox.Engine;
using ChampionsOfKrynn.Formats.Scripting;

namespace ChampionsOfKrynn.Formats.Maps;

public sealed class ExplorationMoveCommandService
{
    private readonly ExplorationMapState map;
    private readonly GameClock clock;
    private readonly ExplorationSearchState search;
    private readonly OverlandMovementState? overland;
    private readonly ExplorationMenuState menu;

    public ExplorationMoveCommandService(
        ExplorationMapState map,
        GameClock clock,
        ExplorationSearchState? search = null,
        OverlandMovementState? overland = null,
        ExplorationMenuState? menu = null)
    {
        this.map = map ?? throw new ArgumentNullException(nameof(map));
        this.clock = clock ?? throw new ArgumentNullException(nameof(clock));
        this.search = search ?? new();
        this.overland = overland;
        this.menu = menu ?? new();
    }

    public ExplorationMoveResult MoveForward(bool searching)
    {
        var result = map.MoveForward();
        clock.Advance(
            searching
                ? GameClockUnit.TenMinutes
                : GameClockUnit.Minute,
            1);
        return result;
    }

    public bool ToggleSearch()
    {
        search.ToggleSearch();
        return search.IsSearching;
    }

    public void EnterOverlandMovementMode()
    {
        menu.EnterMovementMode();
    }

    public void Enter3DMovementMode()
    {
        menu.EnterMovementMode();
    }

    public (Exploration3DInputResult Input, ExplorationMoveResult? Move)
        Move3D(
            ExplorationInput input,
            bool searching)
    {
        var inputResult = ExplorationInputPolicy.Resolve3D(
            menu,
            input);
        if (inputResult.Action is null)
        {
            return (inputResult, null);
        }

        if (inputResult.Action ==
            Exploration3DInputAction.MoveForward)
        {
            return (inputResult, MoveForward(searching));
        }

        _ = inputResult.Action switch
        {
            Exploration3DInputAction.TurnAround => map.TurnAround(),
            Exploration3DInputAction.TurnLeft => map.TurnLeft(),
            Exploration3DInputAction.TurnRight => map.TurnRight(),
            _ => throw new InvalidOperationException(
                "Unsupported 3D exploration input action."),
        };
        return (inputResult, null);
    }

    public ExplorationInputResult MoveOverland(ExplorationInput input)
    {
        if (overland is null)
        {
            throw new InvalidOperationException(
                "Overland movement requires overland state.");
        }

        var inputResult = ExplorationInputPolicy.ResolveOverland(
            menu,
            input);
        if (inputResult.Facing is not { } facing)
        {
            return inputResult;
        }

        var move = overland.Move(facing);
        clock.Advance(GameClockUnit.Hour, move.HoursAdvanced);
        return inputResult with { Move = move };
    }

    public ExplorationAreaResult ToggleAutomap(
        bool currentAutomap,
        bool areaLocked,
        string comparisonArgument,
        string comparisonValue)
    {
        if (!ExplorationAreaPolicy.CanToggleAutomap(
            areaLocked,
            comparisonArgument,
            comparisonValue))
        {
            return new(false, currentAutomap);
        }

        return new(true, !currentAutomap);
    }

    public ExplorationLookResult Look(EclScript script)
    {
        ArgumentNullException.ThrowIfNull(script);
        search.BeginLook();
        clock.Advance(GameClockUnit.TenMinutes, 1);
        return new(
            script.EntryPoints[
                (int)EclEntryPoint.SearchLocation],
            search.IsSearching,
            search.IsLookPending);
    }

    public EclSession StartSearch(EclScript script, GbvmMemory? memory = null)
    {
        ArgumentNullException.ThrowIfNull(script);
        return new(script, EclEntryPoint.SearchLocation, memory);
    }

    public ExplorationSearchRunResult CompleteSearch(
        EclCoordinatorResult scriptResult)
    {
        ArgumentNullException.ThrowIfNull(scriptResult);
        search.CompleteLook();
        return new(
            scriptResult,
            search.IsSearching,
            search.IsLookPending);
    }
}
