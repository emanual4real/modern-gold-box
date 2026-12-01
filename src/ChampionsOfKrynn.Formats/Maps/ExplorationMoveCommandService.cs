using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Formats.Maps;

public sealed class ExplorationMoveCommandService
{
    private readonly ExplorationMapState map;
    private readonly GameClock clock;

    public ExplorationMoveCommandService(
        ExplorationMapState map,
        GameClock clock)
    {
        this.map = map ?? throw new ArgumentNullException(nameof(map));
        this.clock = clock ?? throw new ArgumentNullException(nameof(clock));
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
}
