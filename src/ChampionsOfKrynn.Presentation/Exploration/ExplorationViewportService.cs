using ChampionsOfKrynn.Formats.Maps;

namespace ChampionsOfKrynn.Presentation.Exploration;

public sealed class ExplorationViewportService
{
    private readonly ExplorationViewportBuilder builder = new();

    /// <summary>view3d.pas:Display3DMapView, lines 275-494.</summary>
    /// <param name="map">The map, position and facing.</param>
    /// <param name="outsideIsEmpty">
    /// view3d.pas:GetWallType, line 248: with script 0 or 80 loaded there
    /// are no walls off the map; otherwise the edges wrap.
    /// </param>
    public ExplorationViewport Build(
        ExplorationMapState map,
        bool outsideIsEmpty = false)
    {
        ArgumentNullException.ThrowIfNull(map);
        return builder.Build(
            map.X,
            map.Y,
            map.Facing,
            (x, y, side) => map.GetWallType(x, y, side),
            outsideIsEmpty);
    }
}
