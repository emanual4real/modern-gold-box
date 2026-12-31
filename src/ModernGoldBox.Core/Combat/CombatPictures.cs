namespace ModernGoldBox.Core.Combat;

/// <summary>One picture of a missile's flight: the combat sprite cell (iconAnimations[cell, half]), and whether it is drawn mirrored.</summary>
/// <param name="Cell">The animation slot, 13 and up (COMSPR entry <c>Cell - 13</c>).</param>
/// <param name="Half">The picture's pose, 0 or 1 (COMSPR entry plus 128).</param>
public readonly record struct MissileFrame(byte Cell, byte Half, bool Mirror);

/// <summary>
/// Something flying across the arena as the screen shows it: the pictures, the pace, the sounds and where the picture is at each step. The
/// positions are in thirds of an arena cell. What flies, and along what path, is the game's to say.
/// </summary>
/// <param name="Frames">The pictures in turn; the icon cycles through them one per step.</param>
/// <param name="Pace">The pause after each step, in milliseconds.</param>
/// <param name="Sounds">The sound commands sent as the flight starts, in order.</param>
/// <param name="Positions">The icon's position at each step, in arena thirds; the last is the defender's cell.</param>
/// <param name="Burst">What bursts at the end of a spell's flight (charhlp.pas:ScatterCombatIcon), or null.</param>
public record FlightPath(
    IReadOnlyList<MissileFrame> Frames, int Pace, IReadOnlyList<ushort> Sounds, IReadOnlyList<(int X, int Y)> Positions, ScatterBurst? Burst = null)
{
    /// <summary>The thirds of a cell the arena is measured in for the flight (pathing from cell * 3).</summary>
    public const int Thirds = 3;

    /// <summary>
    /// charhlp.pas:CombatAnimateMovingIcon: the flight between two arena cells, a third of a cell at a time, or null when they are too
    /// close for one (a path under four steps) and there is no burst.
    /// </summary>
    // The view's scrolls along a long shot (charhlp.pas:1128-1250, DKK) are not here: CombatView plays the flight from
    // CombatMovingIconAnimation's plan between the ends of these positions.
    public static FlightPath? Between(
        IReadOnlyList<MissileFrame> frames, int pace, IReadOnlyList<ushort> sounds, int fromX, int fromY, int toX, int toY, ScatterBurst? burst)
    {
        var startX = Math.Clamp(fromX, 0, CombatArenaGrid.Width - 1);
        var startY = Math.Clamp(fromY, 0, CombatArenaGrid.Height - 1);
        var endX = Math.Clamp(toX, 0, CombatArenaGrid.Width - 1);
        var endY = Math.Clamp(toY, 0, CombatArenaGrid.Height - 1);
        var stepper = new GridPathStepper(new GridPoint(startX * Thirds, startY * Thirds), new GridPoint(endX * Thirds, endY * Thirds));
        var points = new List<(int X, int Y)>();
        while (stepper.Next())
        {
            points.Add((stepper.Current.X, stepper.Current.Y));
        }

        // charhlp.pas:1117-1118 (DKK): the source's list holds one entry more than the steps, and a list under four gives no flight.
        if (points.Count + 1 < 4)
        {
            // A burst on the caster's own cell still shows, with no flight before it.
            return burst is null ? null : new FlightPath(frames, pace, sounds, [], burst);
        }

        // The last step is the target's cell, which is drawn on its own (1224-1250).
        var positions = points.Take(points.Count - 1).ToList();
        positions.Add((endX * Thirds, endY * Thirds));
        return new FlightPath(frames, pace, sounds, positions, burst);
    }

    // cbtacts.pas:AdvanceAimTarget passes a delay of 0, leaving the speed to the DOS machine's blits; the port waits this many
    // milliseconds at each third of a cell so that the flight can be seen.
    private const int CursorPace = 10;

    /// <summary>
    /// cbtacts.pas:AdvanceAimTarget (DKK 1689-1715): the aim cursor's flight from one target's cell to the next, or null when they are too
    /// close for one.
    /// </summary>
    public static FlightPath? Cursor(byte cell, int fromX, int fromY, int toX, int toY) =>
        Between([new MissileFrame(cell, 0, false)], CursorPace, [], fromX, fromY, toX, toY, null);

    // charhlp.pas:BuildIconFacings (DKK 1073-1079): the four turns of a spinning thing.
    public static MissileFrame[] Spinning(byte cell) =>
        [new(cell, 0, false), new(cell, 0, true), new(cell, 1, true), new(cell, 1, false)];
}

/// <summary>charhlp.pas:ScatterCombatIcon (DKK 1808-1853): pictures of an animation slot strewn in rings round an arena cell, <c>Radius * 3 + 1</c> rings.</summary>
public sealed record ScatterBurst(byte Cell, int Radius, int X, int Y, ushort Sound);

/// <summary>One step of a creature across the arena, as the screen shows it (cbtacts.pas:CombatMoveCreature, DKK 425-472).</summary>
/// <param name="Quick">The creature is quick-fighting (a party member the computer plays): the view follows it 3 cells, not 1.</param>
/// <param name="Shown">
/// False for a step the source does not draw (GDVars.showTurn off: the creature was out of the view): it is only heard
/// (cbtacts.pas:CombatMoveCreature sends the step sound whether or not it draws).
/// </param>
public sealed record MoveStep<TCreature>(TCreature Creature, int FromX, int FromY, int ToX, int ToY, bool Quick, bool Shown = true)
    where TCreature : CombatCreature
{
    /// <summary>The whole steps left that the computer's move line names, or null for a step shown without it.</summary>
    public int? MovesLeft { get; init; }
}

/// <summary>What the arena view reads of a fight.</summary>
public interface ICombatScene<TCreature>
    where TCreature : CombatCreature
{
    /// <summary>GDVars.creatures: everyone in the fight, slot 1 first.</summary>
    IReadOnlyList<TCreature> Creatures { get; }

    CombatMap<TCreature> Map { get; }

    CombatArenaGrid Arena { get; }
}

/// <summary>How a thing in flight is drawn.</summary>
public enum FlightShape
{
    /// <summary>An arrow or bolt, pointing the way of the shot: cells 13 and 14.</summary>
    Aimed,

    /// <summary>Spinning: cell 16.</summary>
    SpinningBlade,

    /// <summary>Spinning: cell 17.</summary>
    SpinningSecond,

    /// <summary>A two-picture shot: cell 21.</summary>
    Shot,

    /// <summary>Any other thing thrown: cell 20, two pictures.</summary>
    Thrown,
}

/// <summary>The pictures and pace of each shape of flight, which every game shares (cbtacts.pas:AnimateMissile; OVL13.PAS:ShowAttackAnimation).</summary>
public static class FlightShapes
{
    public static (IReadOnlyList<MissileFrame> Frames, int Pace) Of(FlightShape shape, GridDirection direction)
    {
        var way = (int)direction;
        return shape switch
        {
            FlightShape.Aimed => ([AimedFrame(way)], 10),
            FlightShape.SpinningBlade => (FlightPath.Spinning(16), 50),
            FlightShape.SpinningSecond => (FlightPath.Spinning(17), 50),
            FlightShape.Shot => ([new(21, 0, false), new(21, 1, false)], 10),
            _ => ([new(20, 0, false), new(20, 1, false)], 20),
        };
    }

    private static MissileFrame AimedFrame(int way)
    {
        if ((way & 1) == 0)
        {
            return new((byte)((way % 4) + 13), (byte)(way / 4), false);
        }

        return way is (int)GridDirection.SouthEast or (int)GridDirection.SouthWest
            ? new(14, 1, way == (int)GridDirection.SouthWest)
            : new(14, 0, way == (int)GridDirection.NorthWest);
    }
}
