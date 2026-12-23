namespace ModernGoldBox.Engine;

/// <summary>
/// A Bresenham line walked one step at a time: pathing.pas:104-116
/// PathFind initialises it and pathing.pas:118-166 NextPathStep advances
/// it, keeping the doubled distance walked (2 a straight step, 3 a
/// diagonal) in <see cref="Distance"/>. The state is the source's
/// TPathState (types.pas:375-393), less lastDirection.
/// </summary>
public sealed class GridPathStepper
{
    private readonly int deltaX;
    private readonly int deltaY;
    private readonly int stepX;
    private readonly int stepY;
    private int error;

    /// <summary>PathFind: starts at <paramref name="start"/>.</summary>
    public GridPathStepper(GridPoint start, GridPoint end)
    {
        Start = start;
        End = end;
        Current = start;
        deltaX = Math.Abs(end.X - start.X);
        deltaY = Math.Abs(end.Y - start.Y);
        stepX = Math.Sign(end.X - start.X);
        stepY = Math.Sign(end.Y - start.Y);
    }

    public GridPoint Start { get; }

    public GridPoint End { get; }

    public GridPoint Current { get; private set; }

    /// <summary>
    /// The doubled distance walked. A Byte in the source, so it wraps;
    /// callers may add to it, as magic.pas:1897 LightningPath does.
    /// </summary>
    public byte Distance { get; set; }

    /// <summary>
    /// NextPathStep: one step along the major axis, plus one along the
    /// minor axis when the error term reaches the major delta. False, with
    /// nothing moved, once the major coordinate has reached the end.
    /// </summary>
    public bool Next()
    {
        if (deltaX >= deltaY)
        {
            if (Current.X == End.X)
            {
                return false;
            }
            var x = Current.X + stepX;
            var y = Current.Y;
            error += deltaY * 2;
            Distance = unchecked((byte)(Distance + 2));
            if (error >= deltaX)
            {
                error -= deltaX * 2;
                y += stepY;
                Distance = unchecked((byte)(Distance + 1));
            }
            Current = new(x, y);
            return true;
        }

        if (Current.Y == End.Y)
        {
            return false;
        }
        var nextY = Current.Y + stepY;
        var nextX = Current.X;
        error += deltaX * 2;
        Distance = unchecked((byte)(Distance + 2));
        if (error >= deltaY)
        {
            error -= deltaY * 2;
            nextX += stepX;
            Distance = unchecked((byte)(Distance + 1));
        }
        Current = new(nextX, nextY);
        return true;
    }
}
