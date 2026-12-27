namespace ModernGoldBox.Presentation.Menus;

/// <summary>mouse.pas and joystick.pas (DKK): turning a mouse move or a joystick reading into a direction key or a zone.</summary>
public static class PointerRules
{
    // gdconsts.pas:2413-2415: the stick's zone by row and column band; 8 is the centre.
    private static readonly byte[,] ZoneMap =
    {
        { 7, 7, 0, 0, 1, 1 },
        { 7, 8, 8, 8, 8, 1 },
        { 6, 8, 8, 8, 8, 2 },
        { 6, 8, 8, 8, 8, 2 },
        { 5, 8, 8, 8, 8, 3 },
        { 5, 5, 4, 4, 3, 3 },
    };

    // c_keys.pas: the extended scan codes of the arrow, page, home and end keys.
    private const byte Up = 72, PageUp = 73, Right = 77, PageDown = 81, Down = 80, End = 79, Left = 75, Home = 71;

    /// <summary>
    /// mouse.pas:MouseDirection (115): the scan code of the arrow key a mouse move stands for: the eight sectors around the old position,
    /// tried north, east, south, west, then the four diagonals.
    /// </summary>
    // SOURCE DEFECT (C# requirement): mouse.pas:123-148 loop over the directions until one fits, with no end and `sc` unset when none
    // does; none cannot happen for the sectors above except through integer rounding of the slopes, and then 0 is returned here.
    public static byte MouseDirection(int oldX, int oldY, int newX, int newY)
    {
        var dx = Math.Abs(newX - oldX);
        var dy = Math.Abs(newY - oldY);
        var steep = dx * 618 / 256;
        var shallow = dx * 106 / 256;
        if (newY <= oldY && steep <= dy) return Up;
        if (newX >= oldX && shallow >= dy) return Right;
        if (newY >= oldY && steep <= dy) return Down;
        if (newX <= oldX && shallow >= dy) return Left;
        var diagonal = steep >= dy && shallow <= dy;
        if (newY < oldY && newX > oldX && diagonal) return PageUp;
        if (newY > oldY && newX > oldX && diagonal) return PageDown;
        if (newY > oldY && newX < oldX && diagonal) return End;
        if (newY < oldY && newX < oldX && diagonal) return Home;
        return 0;
    }

    /// <summary>
    /// joystick.pas:JoyZone (61): the zone 0..7 of a stick reading, 8 for the centre, from the five thresholds of each axis (thr[1..5]):
    /// the band is the last threshold below the reading.
    /// </summary>
    /// <param name="xThresholds">GDVars.joyCalib[joy].x.thr, index 0 for thr[1].</param>
    /// <param name="yThresholds">GDVars.joyCalib[joy].y.thr.</param>
    public static byte JoyZone(ushort x, ushort y, IReadOnlyList<ushort> xThresholds, IReadOnlyList<ushort> yThresholds)
    {
        var column = 0;
        var row = 0;
        for (var i = 1; i <= 5; i++)
        {
            if (xThresholds[i - 1] < x)
            {
                column = i;
            }
            if (yThresholds[i - 1] < y)
            {
                row = i;
            }
        }
        return ZoneMap[row, column];
    }

    /// <summary>joystick.pas:GetJoystick (113): the button (2 before 1, 0 for none) of the first stick.</summary>
    public static int JoystickButton(bool button1, bool button2) => button2 ? 2 : button1 ? 1 : 0;
}
