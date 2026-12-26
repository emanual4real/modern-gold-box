namespace ModernGoldBox.Formats;

/// <summary>
/// The 3D view slice builder both games share: CoK view3d.pas and DKK view3d.pas
/// (Display3DMapView) differ only in names and layout.
/// </summary>
public sealed class ExplorationViewportBuilder
{
    // gdconsts.pas:viewSliceTable, lines 322-324: xCol and yRow.
    private static readonly int[] SliceColumn = [5, 4, 6, 4, 2, 7, 2, 0, 9, 5];
    private static readonly int[] SliceRow = [4, 3, 3, 3, 1, 1, 1, 0, 0, 4];

    /// <summary>view3d.pas:Display3DMapView, lines 275-494.</summary>
    /// <param name="map">The map, position and facing.</param>
    /// <param name="outsideIsEmpty">
    /// view3d.pas:GetWallType, line 248: with script 0 or 80 loaded there
    /// are no walls off the map; otherwise the edges wrap.
    /// </param>
    public ExplorationViewport Build(
        int x0,
        int y0,
        MapFacing facing,
        Func<int, int, MapFacing, byte> wallType,
        bool outsideIsEmpty = false)
    {
        ArgumentNullException.ThrowIfNull(wallType);
        var slices = new List<ExplorationWallSlice>();
        // SOURCE DEFECT (C# requirement): view3d.pas:GetWallType (DKK) sets no result for a diagonal side, which a party turned
        // diagonally overland asks for. C# has no undefined value to draw, so a diagonal facing shows no walls.
        if (((int)facing & 1) != 0)
        {
            return new(0, 0, 0, 0, slices);
        }

        var left = Turn(facing, 6);
        var right = Turn(facing, 2);
        var (dx, dy) = Delta(facing);
        var (lx, ly) = Delta(left);
        var (rx, ry) = Delta(right);

        byte Wall(int x, int y, MapFacing side)
        {
            var outside = x is < 0 or > 15 || y is < 0 or > 15;
            if (outside && outsideIsEmpty)
            {
                return 0;
            }
            // Lines 251-252: anything past an edge is the far edge.
            x = x > 15 ? 0 : x < 0 ? 15 : x;
            y = y > 15 ? 0 : y < 0 ? 15 : y;
            return wallType(x, y, side);
        }

        void Draw(byte wall, int form, int offset)
        {
            if (wall != 0)
            {
                slices.Add(new(
                    wall,
                    form,
                    SliceColumn[form] + offset,
                    SliceRow[form]));
            }
        }

        // Lines 311-374: the far fronts, sweeping out to one side, with the
        // corner piece (form 9) between neighbouring fronts.
        void FarFronts(
            int x,
            int y,
            (int X, int Y) step,
            MapFacing outward,
            MapFacing inward,
            int direction)
        {
            var (ix, iy) = Delta(inward);
            var offset = 0;
            byte previous = 0;
            for (var side = 0; side < 4; side++)
            {
                var front = Wall(x, y, facing);
                var outside = x is < 0 or > 15 || y is < 0 or > 15;
                if (outside && Wall(x, y, inward) == 0)
                {
                    previous = 0;
                }
                if (front != 0)
                {
                    Draw(previous, 9, offset - direction);
                    previous = front;
                    Draw(front, 0, offset);
                }
                else
                {
                    // The wall between this cell and the one before it.
                    if (previous != 0 && Wall(x + ix, y + iy, outward) != 0)
                    {
                        Draw(previous, 9, offset - direction);
                    }
                    previous = 0;
                }
                offset += 2 * direction;
                x += step.X;
                y += step.Y;
            }
        }

        // Lines 375-412: the far side walls.
        void FarSides(int x, int y, MapFacing outward, int form, int direction)
        {
            var (sx, sy) = Delta(outward);
            for (var side = 0; side < 3; side++)
            {
                Draw(
                    Wall(x, y, outward),
                    form,
                    direction * (2 * side + (side == 0 ? 0 : 1)));
                x += sx;
                y += sy;
            }
        }

        var farX = x0 + 2 * dx;
        var farY = y0 + 2 * dy;
        FarFronts(farX, farY, (lx, ly), left, right, -1);
        FarFronts(farX, farY, (rx, ry), right, left, 1);
        FarSides(farX, farY, left, 1, -1);
        FarSides(farX, farY, right, 2, 1);

        // Lines 414-453: one cell ahead, from two cells out to the middle.
        var middleX = x0 + dx;
        var middleY = y0 + dy;
        for (var side = 0; side < 3; side++)
        {
            var x = middleX + (2 - side) * lx;
            var y = middleY + (2 - side) * ly;
            Draw(Wall(x, y, facing), 3, -6 + 3 * side);
            Draw(Wall(x, y, left), 4, -6 + 3 * side);
        }
        for (var side = 0; side < 3; side++)
        {
            var x = middleX + (2 - side) * rx;
            var y = middleY + (2 - side) * ry;
            Draw(Wall(x, y, facing), 3, 6 - 3 * side);
            Draw(Wall(x, y, right), 5, 6 - 3 * side);
        }

        // Lines 455-485: the party's row.
        for (var side = 0; side < 2; side++)
        {
            var x = x0 + (1 - side) * lx;
            var y = y0 + (1 - side) * ly;
            Draw(Wall(x, y, facing), 6, -7 + 7 * side);
            Draw(Wall(x, y, left), 7, -7 + 7 * side);
        }
        for (var side = 0; side < 2; side++)
        {
            var x = x0 + (1 - side) * rx;
            var y = y0 + (1 - side) * ry;
            Draw(Wall(x, y, facing), 6, 7 - 7 * side);
            Draw(Wall(x, y, right), 8, 7 - 7 * side);
        }

        var frontDistance = 0;
        byte frontWall = 0;
        for (; frontDistance <= 2; frontDistance++)
        {
            frontWall = Wall(
                x0 + frontDistance * dx,
                y0 + frontDistance * dy,
                facing);
            if (frontWall != 0)
            {
                break;
            }
        }

        return new(
            frontWall,
            frontDistance,
            Wall(x0, y0, left),
            Wall(x0, y0, right),
            slices);
    }

    private static MapFacing Turn(MapFacing facing, int steps) =>
        (MapFacing)(((int)facing + steps) & 7);

    private static (int X, int Y) Delta(MapFacing facing) =>
        facing switch
        {
            MapFacing.North => (0, -1),
            MapFacing.East => (1, 0),
            MapFacing.South => (0, 1),
            MapFacing.West => (-1, 0),
            _ => throw new InvalidOperationException(),
        };
}
