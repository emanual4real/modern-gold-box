using ChampionsOfKrynn.Core.Exploration;
using ChampionsOfKrynn.Core.Game;
using ModernGoldBox.Engine;
using ChampionsOfKrynn.Formats.Scripting;

namespace ChampionsOfKrynn.Formats.Maps;

public sealed class ExplorationMoveCommandService
{
    private readonly ExplorationMapState map;
    private readonly GameClock clock;
    private readonly ExplorationSearchState search;
    private readonly ExplorationMenuState menu;
    private readonly IGameTime? gameTime;

    public ExplorationMoveCommandService(
        ExplorationMapState map,
        GameClock clock,
        ExplorationSearchState? search = null,
        OverlandMovementState? overland = null,
        ExplorationMenuState? menu = null,
        IGameTime? gameTime = null)
    {
        this.map = map ?? throw new ArgumentNullException(nameof(map));
        this.clock = clock ?? throw new ArgumentNullException(nameof(clock));
        this.search = search ?? new();
        Overland = overland;
        this.menu = menu ?? new();
        this.gameTime = gameTime;
    }

    /// <summary>
    /// The overland cursor while the interface is the overland map, or
    /// null in the 3D view. A script write to VIEW_3D replaces it
    /// (eclmenu.pas:WriteGbvm, lines 655-662).
    /// </summary>
    public OverlandMovementState? Overland { get; set; }

    // GameTime.AdvanceTime (gametime.pas:195-210).
    private void AdvanceTime(byte amount, GameClockUnit unit)
    {
        if (gameTime is not null)
        {
            gameTime.AdvanceTime(amount, unit);
            return;
        }
        // PORT DEFECT: without a game-time owner (gametime.pas:195-210)
        // only the clock advances: no year aging, ornament steps or
        // effect aging. Production callers pass the camp session.
        clock.Advance(unit, amount);
    }

    public ExplorationMoveResult MoveForward(bool searching)
    {
        var result = map.MoveForward();
        // explore.pas:277-280.
        AdvanceTime(
            1,
            searching
                ? GameClockUnit.TenMinutes
                : GameClockUnit.Minute);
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
        if (Overland is null)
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

        var move = Overland.Move(facing);
        // explore.pas:306.
        AdvanceTime(
            checked((byte)move.HoursAdvanced),
            GameClockUnit.Hour);
        return inputResult with { Move = move };
    }

    /// <summary>
    /// explore.pas:MovePartyWilderness (lines 284-307): one overland cell
    /// in the party's facing, kept on the map, and twelve hours.
    /// </summary>
    public OverlandMoveResult MoveWilderness()
    {
        if (Overland is null)
        {
            throw new InvalidOperationException(
                "Overland movement requires overland state.");
        }

        var move = Overland.Move(Overland.Facing);
        // explore.pas:306.
        AdvanceTime(
            checked((byte)move.HoursAdvanced),
            GameClockUnit.Hour);
        return move;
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
        BeginLook();
        return new(
            script.EntryPoints[
                (int)EclEntryPoint.SearchLocation],
            search.IsSearching,
            search.IsLookPending);
    }

    /// <summary>
    /// explore.pas:MapMainMenu 'L', lines 363 and 365: searchFlags or $02,
    /// then AdvanceTime(1, 2), ten minutes.
    /// </summary>
    public void BeginLook()
    {
        search.BeginLook();
        AdvanceTime(1, GameClockUnit.TenMinutes);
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
