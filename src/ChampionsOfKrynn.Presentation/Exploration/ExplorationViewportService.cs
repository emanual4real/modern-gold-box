using ChampionsOfKrynn.Formats.Maps;

namespace ChampionsOfKrynn.Presentation.Exploration;

public sealed class ExplorationViewportService
{
    public ExplorationViewport Build(
        ExplorationMapState map)
    {
        ArgumentNullException.ThrowIfNull(map);
        var left = Turn(map.Facing, -2);
        var right = Turn(map.Facing, 2);
        var leftWall = map.GetWallType(map.X, map.Y, left);
        var rightWall = map.GetWallType(map.X, map.Y, right);
        var x = map.X;
        var y = map.Y;
        for (var distance = 0; distance <= 2; distance++)
        {
            var frontWall = map.GetWallType(
                x,
                y,
                map.Facing);
            if (frontWall != 0)
            {
                return new(
                    frontWall,
                    distance,
                    leftWall,
                    rightWall);
            }
            (x, y) = Step(x, y, map.Facing);
        }

        return new(0, 3, leftWall, rightWall);
    }

    private static MapFacing Turn(
        MapFacing facing,
        int steps) =>
        (MapFacing)((((int)facing + steps) & 7));

    private static (int X, int Y) Step(
        int x,
        int y,
        MapFacing facing) =>
        facing switch
        {
            MapFacing.North => (x, (y - 1) & 15),
            MapFacing.East => ((x + 1) & 15, y),
            MapFacing.South => (x, (y + 1) & 15),
            MapFacing.West => ((x - 1) & 15, y),
            _ => throw new InvalidOperationException(),
        };
}
