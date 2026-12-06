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
        var leftWalls = new byte[3];
        var rightWalls = new byte[3];
        var nearFrontWalls = new byte[3];
        var midFrontWalls = new byte[5];
        var x = map.X;
        var y = map.Y;
        byte frontWall = 0;
        var frontDistance = 3;
        for (var distance = 0; distance <= 2; distance++)
        {
            leftWalls[distance] = map.GetWallType(
                x,
                y,
                left);
            rightWalls[distance] = map.GetWallType(
                x,
                y,
                right);
            frontWall = map.GetWallType(
                x,
                y,
                map.Facing);
            if (frontWall != 0)
            {
                frontDistance = distance;
                break;
            }
            (x, y) = Step(x, y, map.Facing);
        }

        var (middleX, middleY) =
            Step(map.X, map.Y, map.Facing);
        var (farX, farY) =
            Step(middleX, middleY, map.Facing);
        SampleLateralWalls(
            map,
            map.X,
            map.Y,
            left,
            right,
            nearFrontWalls);
        SampleLateralWalls(
            map,
            middleX,
            middleY,
            left,
            right,
            midFrontWalls);
        var (farLeftX, farLeftY) =
            Step(farX, farY, left);
        var (farRightX, farRightY) =
            Step(farX, farY, right);
        return new(
            frontWall,
            frontDistance,
            leftWalls,
            rightWalls,
            nearFrontWalls,
            midFrontWalls,
            map.GetWallType(
                farLeftX,
                farLeftY,
                map.Facing),
            map.GetWallType(
                farRightX,
                farRightY,
                map.Facing));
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

    private static void SampleLateralWalls(
        ExplorationMapState map,
        int centerX,
        int centerY,
        MapFacing left,
        MapFacing right,
        byte[] walls)
    {
        var radius = (walls.Length - 1) / 2;
        for (var offset = -radius;
             offset <= radius;
             offset++)
        {
            var (x, y) = (centerX, centerY);
            var direction = offset < 0 ? left : right;
            for (var step = 0;
                 step < Math.Abs(offset);
                 step++)
            {
                (x, y) = Step(x, y, direction);
            }
            walls[offset + radius] =
                map.GetWallType(x, y, map.Facing);
        }
    }
}
