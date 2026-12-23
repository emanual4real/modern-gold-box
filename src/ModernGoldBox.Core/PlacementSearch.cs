namespace ModernGoldBox.Engine;

/// <summary>
/// One team's start for <see cref="PlacementSearch.Find"/>.
/// </summary>
/// <param name="Team">0 for the party's side, 1 for the other.</param>
/// <param name="DirectionIndex">The team's facing as 0 to 3 (north, east, south, west).</param>
/// <param name="OriginX">The team's anchor, in map cells from the party.</param>
/// <param name="OriginY">The team's anchor, in map cells from the party.</param>
/// <param name="Rows">How many tries make up a leg of the first sweep (the team's placement rows).</param>
/// <param name="IsPassageOpen">Whether a direction from the anchor is open; always true outdoors.</param>
public sealed record PlacementTeam(
    int Team,
    int DirectionIndex,
    int OriginX,
    int OriginY,
    int Rows,
    Func<GridDirection, bool> IsPassageOpen);

/// <summary>
/// Tries to place a creature on a square of the placement grid. Returns true when it did, which takes the square.
/// </summary>
/// <param name="quadX">The square's column, 0 to 10.</param>
/// <param name="quadY">The square's row, 0 to 5.</param>
/// <param name="baseX">The ring's anchor column offset from the party.</param>
/// <param name="baseY">The ring's anchor row offset from the party.</param>
/// <param name="ring">The ring, 0 to 3.</param>
public delegate bool PlacementProbe(int quadX, int quadY, int baseX, int baseY, int ring);

/// <summary>
/// The search for a free square for a creature (combatst.pas:QuadFullyOff, TryPlaceAt and FindPlacement). Champions of
/// Krynn (combatst.pas:549-715) and Death Knights of Krynn (combatst.pas:510-672) share the search and its tables
/// (checked against gdconsts.pas of both games). What differs, and stays with each game, is the test of one square
/// (<see cref="PlacementProbe"/>), how teams are set up, and <c>PlaceAllCreatures</c>.
/// </summary>
public static class PlacementSearch
{
    /// <summary>Per team direction and ring, the direction the ring's anchor moves to (ringDirectionTable).</summary>
    public static readonly GridDirection[,] RingDirections =
    {
        { GridDirection.Center, GridDirection.South, GridDirection.West, GridDirection.East },
        { GridDirection.Center, GridDirection.West, GridDirection.South, GridDirection.North },
        { GridDirection.Center, GridDirection.North, GridDirection.West, GridDirection.East },
        { GridDirection.Center, GridDirection.East, GridDirection.North, GridDirection.South },
    };

    /// <summary>Per quadrant, the direction a creature placed there faces, and the sweep directions (quadrantDirections).</summary>
    public static readonly GridDirection[] QuadrantDirections =
    [
        GridDirection.NorthWest,
        GridDirection.East,
        GridDirection.SouthEast,
        GridDirection.West,
    ];

    /// <summary>Per ring and row, the first and last column a team may be placed in (placementBandTable).</summary>
    public static readonly (byte First, byte Last)[,] PlacementBands =
    {
        { (1, 0), (1, 0), (1, 0), (2, 9), (3, 10), (4, 10) },
        { (0, 2), (0, 3), (1, 4), (2, 5), (3, 6), (4, 7) },
        { (0, 6), (0, 7), (1, 8), (1, 0), (1, 0), (1, 0) },
        { (3, 6), (4, 7), (5, 8), (6, 9), (7, 10), (8, 10) },
        { (0, 6), (0, 7), (1, 8), (2, 9), (3, 10), (4, 10) },
    };

    // ringQuadrantTable: per team direction and ring, the quadrant the ring starts in (times two).
    private static readonly byte[,] RingQuadrants =
    {
        { 0, 0, 2, 6 },
        { 2, 2, 0, 4 },
        { 4, 4, 2, 6 },
        { 6, 6, 4, 0 },
    };

    // quadrantStartXTable and quadrantStartYTable: per corridor flag (ring above 0) and quadrant.
    private static readonly short[,] QuadrantStartX =
    {
        { 5, 4, 5, 6 },
        { 3, 8, 7, 2 },
    };

    private static readonly short[,] QuadrantStartY =
    {
        { 3, 2, 2, 3 },
        { 0, 2, 5, 3 },
    };

    /// <summary>True when a square is off the 11 by 6 grid on both axes.</summary>
    public static bool QuadFullyOff(int quadX, int quadY) =>
        (quadX < 0 || quadX >= 11) &&
        (quadY < 0 || quadY >= 6);

    /// <summary>
    /// Searches the team's placement grid in zigzag legs from the ring's start square. A leg ends at a square partly
    /// off the grid or after a set number of tries, and the next leg starts a step further back; for team 0 facing
    /// diagonally, ring 0's first step back is doubled when any of the ring's three directions is open. A square fully
    /// off the grid moves on to the next ring whose direction is open, up to ring 3.
    /// </summary>
    /// <returns>True when <paramref name="probe"/> placed the creature; false when no ring is left.</returns>
    public static bool Find(PlacementTeam team, PlacementProbe probe)
    {
        ArgumentNullException.ThrowIfNull(team);
        ArgumentNullException.ThrowIfNull(probe);

        var firstTraversal = true;
        var failed = false;
        var traversalState = 1;
        byte legOffset = 0;
        byte ring = 0;
        var baseQuadX = team.OriginX;
        var baseQuadY = team.OriginY;
        var placed = false;
        short legOriginX = 0;
        short legOriginY = 0;
        byte legLength = 1;
        byte attempts = 1;

        do
        {
            var quadrant = (byte)(RingQuadrants[team.DirectionIndex, ring] / 2);
            var stepA = Delta(QuadrantDirections[(quadrant + 2) % 4]);
            var stepB = Delta(QuadrantDirections[(quadrant + 1) % 4]);
            var stepC = Delta(QuadrantDirections[(quadrant + 3) % 4]);
            short quadX;
            short quadY;
            switch (traversalState)
            {
                case 1:
                    legOriginX = checked((short)(QuadrantStartX[ring > 0 ? 1 : 0, quadrant] + stepA.X * legOffset));
                    legOriginY = checked((short)(QuadrantStartY[ring > 0 ? 1 : 0, quadrant] + stepA.Y * legOffset));
                    quadX = legOriginX;
                    quadY = legOriginY;
                    legLength = 1;
                    traversalState = 2;
                    attempts = 1;
                    break;
                case 2:
                    quadX = checked((short)(legOriginX + stepB.X * legLength));
                    quadY = checked((short)(legOriginY + stepB.Y * legLength));
                    traversalState = 3;
                    attempts++;
                    break;
                default:
                    quadX = checked((short)(legOriginX + stepC.X * legLength));
                    quadY = checked((short)(legOriginY + stepC.Y * legLength));
                    traversalState = 2;
                    legLength++;
                    attempts++;
                    break;
            }

            var outsideGrid = quadX is < 0 or > 10 || quadY is < 0 or > 5;
            if (traversalState > 1 &&
                (outsideGrid && !QuadFullyOff(quadX, quadY) ||
                 firstTraversal && attempts >= team.Rows ||
                 !firstTraversal && attempts > 11))
            {
                legOffset++;
                if (team.Team == 0 &&
                    (team.DirectionIndex & 1) != 0 &&
                    ring == 0 &&
                    legOffset == 1 &&
                    AnyPassageOpen(team))
                {
                    legOffset++;
                }
                traversalState = 1;
                firstTraversal = false;
            }

            if (outsideGrid && QuadFullyOff(quadX, quadY))
            {
                traversalState = 0;
                while (ring < 3 && traversalState != 1)
                {
                    ring++;
                    var direction = RingDirections[team.DirectionIndex, ring];
                    if (team.IsPassageOpen(direction))
                    {
                        var delta = Delta(direction);
                        baseQuadX = team.OriginX + delta.X;
                        baseQuadY = team.OriginY + delta.Y;
                        legOffset = 0;
                        traversalState = 1;
                    }
                }
                if (traversalState != 1)
                {
                    failed = true;
                }
            }

            if (!outsideGrid)
            {
                placed = probe(quadX, quadY, baseQuadX, baseQuadY, ring);
            }
        }
        while (!placed && !failed);

        return placed;
    }

    private static bool AnyPassageOpen(PlacementTeam team)
    {
        for (var index = 1; index <= 3; index++)
        {
            if (team.IsPassageOpen(RingDirections[team.DirectionIndex, index]))
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>The column and row step of a direction (dirDeltaX and dirDeltaY).</summary>
    public static (int X, int Y) Delta(GridDirection direction) =>
        direction switch
        {
            GridDirection.North => (0, -1),
            GridDirection.NorthEast => (1, -1),
            GridDirection.East => (1, 0),
            GridDirection.SouthEast => (1, 1),
            GridDirection.South => (0, 1),
            GridDirection.SouthWest => (-1, 1),
            GridDirection.West => (-1, 0),
            GridDirection.NorthWest => (-1, -1),
            _ => (0, 0),
        };
}
