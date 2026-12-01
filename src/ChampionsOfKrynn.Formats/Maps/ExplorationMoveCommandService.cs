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
        return inputResult;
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

    public EclSession StartSearch(EclScript script)
    {
        ArgumentNullException.ThrowIfNull(script);
        return new(script, EclEntryPoint.SearchLocation);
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
