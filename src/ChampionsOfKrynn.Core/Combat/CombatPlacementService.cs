using ChampionsOfKrynn.Core.Characters;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Combat;

public sealed class CombatPlacementService
{
    private static readonly GridDirection[,] RingDirections =
    {
        {
            GridDirection.Center,
            GridDirection.South,
            GridDirection.West,
            GridDirection.East,
        },
        {
            GridDirection.Center,
            GridDirection.West,
            GridDirection.South,
            GridDirection.North,
        },
        {
            GridDirection.Center,
            GridDirection.North,
            GridDirection.West,
            GridDirection.East,
        },
        {
            GridDirection.Center,
            GridDirection.East,
            GridDirection.North,
            GridDirection.South,
        },
    };
    private static readonly byte[,] RingQuadrants =
    {
        { 0, 0, 2, 6 },
        { 2, 2, 0, 4 },
        { 4, 4, 2, 6 },
        { 6, 6, 4, 0 },
    };
    private static readonly GridDirection[] QuadrantDirections =
    [
        GridDirection.NorthWest,
        GridDirection.East,
        GridDirection.SouthEast,
        GridDirection.West,
    ];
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
    private static readonly (byte First, byte Last)[,] PlacementBands =
    {
        { (1, 0), (1, 0), (1, 0), (2, 9), (3, 10), (4, 10) },
        { (0, 2), (0, 3), (1, 4), (2, 5), (3, 6), (4, 7) },
        { (0, 6), (0, 7), (1, 8), (1, 0), (1, 0), (1, 0) },
        { (3, 6), (4, 7), (5, 8), (6, 9), (7, 10), (8, 10) },
        { (0, 6), (0, 7), (1, 8), (2, 9), (3, 10), (4, 10) },
    };

    private readonly ICombatArenaMap arena;
    private readonly DungeonArenaGenerator? dungeon;
    private readonly IDungeonArenaSource? dungeonSource;
    private readonly int partyX;
    private readonly int partyY;
    private readonly bool overland;

    public CombatPlacementService(
        ICombatArenaMap arena,
        IDungeonArenaSource? dungeonSource = null,
        int partyX = 0,
        int partyY = 0,
        bool overland = true)
    {
        this.arena = arena ??
            throw new ArgumentNullException(nameof(arena));
        if (partyX is < 0 or > 15 ||
            partyY is < 0 or > 15)
        {
            throw new ArgumentOutOfRangeException(
                nameof(partyX));
        }
        this.dungeonSource = dungeonSource;
        this.partyX = partyX;
        this.partyY = partyY;
        this.overland = overland;
        dungeon = dungeonSource is null
            ? null
            : new DungeonArenaGenerator(
                new ZeroRandom());
        if (!overland && dungeonSource is null)
        {
            throw new ArgumentException(
                "Dungeon placement requires a dungeon source.",
                nameof(dungeonSource));
        }
    }

    public IReadOnlyList<CombatantState> PlaceAll(
        IReadOnlyList<CombatantState> combatants,
        GridDirection partyFacing,
        int monsterDistance,
        byte? nonPartyMorale = null)
    {
        ArgumentNullException.ThrowIfNull(combatants);
        ValidateFacing(partyFacing);
        ArgumentOutOfRangeException.ThrowIfNegative(
            monsterDistance);
        foreach (var combatant in combatants)
        {
            combatant.Facing = InitialFacing(
                partyFacing,
                combatant.Side);
            if (combatant.Side == CombatSide.Player &&
                !combatant.IsPartyMember &&
                nonPartyMorale is { } morale)
            {
                var currentMorale =
                    combatant.Character.Identity.Npc & 0x7F;
                if (currentMorale is 0 or > 102)
                {
                    combatant.Character.Identity.SetNpc(
                        checked((byte)(morale + 0x80)));
                }
            }
        }
        // charhlp.pas:CountTeams, lines 1362-1374: only creatures in play
        // size a team's formation.
        var playerCount = combatants.Count(
            combatant => combatant.Side == CombatSide.Player &&
                combatant.Character.InPlay);
        var enemyCount = combatants.Count(
            combatant => combatant.Side == CombatSide.Enemy &&
                combatant.Character.InPlay);
        var teamContexts = new[]
        {
            new TeamPlacementContext(
                team: 0,
                direction: TeamDirection(
                    partyFacing)),
            new TeamPlacementContext(
                team: 1,
                direction: TeamDirection(
                    Opposite(partyFacing))),
        };
        teamContexts[0].PlacementRows =
            checked((byte)((playerCount + 1) / 2));
        teamContexts[1].PlacementRows =
            checked((byte)((enemyCount + 1) / 2));
        teamContexts[1].OriginX =
            DirectionDelta(partyFacing).X * monsterDistance;
        teamContexts[1].OriginY =
            DirectionDelta(partyFacing).Y * monsterDistance;
        InitializeAvailability(teamContexts);

        var occupied = new HashSet<CombatPosition>();
        var unplaced = new List<CombatantState>();
        foreach (var combatant in combatants)
        {
            var context = teamContexts[
                combatant.Side == CombatSide.Player ? 0 : 1];
            if (!FindPlacement(
                    context,
                    combatant,
                    occupied))
            {
                unplaced.Add(combatant);
            }
        }
        return unplaced;
    }

    public static bool QuadFullyOff(int quadX, int quadY) =>
        (quadX < 0 || quadX >= 11) &&
        (quadY < 0 || quadY >= 6);

    private bool FindPlacement(
        TeamPlacementContext context,
        CombatantState combatant,
        HashSet<CombatPosition> occupied)
    {
        var firstTraversal = true;
        var failed = false;
        var traversalState = 1;
        byte legOffset = 0;
        byte ring = 0;
        var baseQuadX = context.OriginX;
        var baseQuadY = context.OriginY;
        var placed = false;
        short legOriginX = 0;
        short legOriginY = 0;
        byte legLength = 1;
        byte attempts = 1;

        do
        {
            var quadrant = (byte)(
                RingQuadrants[
                    context.DirectionIndex,
                    ring] / 2);
            var stepA = DirectionDelta(
                QuadrantDirections[
                    (quadrant + 2) % 4]);
            var stepB = DirectionDelta(
                QuadrantDirections[
                    (quadrant + 1) % 4]);
            var stepC = DirectionDelta(
                QuadrantDirections[
                    (quadrant + 3) % 4]);
            short quadX;
            short quadY;
            switch (traversalState)
            {
                case 1:
                    legOriginX = checked((short)(
                        QuadrantStartX[
                            ring > 0 ? 1 : 0,
                            quadrant] +
                        stepA.X * legOffset));
                    legOriginY = checked((short)(
                        QuadrantStartY[
                            ring > 0 ? 1 : 0,
                            quadrant] +
                        stepA.Y * legOffset));
                    quadX = legOriginX;
                    quadY = legOriginY;
                    legLength = 1;
                    traversalState = 2;
                    attempts = 1;
                    break;
                case 2:
                    quadX = checked((short)(
                        legOriginX +
                        stepB.X * legLength));
                    quadY = checked((short)(
                        legOriginY +
                        stepB.Y * legLength));
                    traversalState = 3;
                    attempts++;
                    break;
                default:
                    quadX = checked((short)(
                        legOriginX +
                        stepC.X * legLength));
                    quadY = checked((short)(
                        legOriginY +
                        stepC.Y * legLength));
                    traversalState = 2;
                    legLength++;
                    attempts++;
                    break;
            }

            var outsideGrid =
                quadX is < 0 or > 10 ||
                quadY is < 0 or > 5;
            if (traversalState > 1 &&
                (outsideGrid && !QuadFullyOff(quadX, quadY) ||
                 firstTraversal &&
                 attempts >= context.PlacementRows ||
                 !firstTraversal &&
                 attempts > 11))
            {
                legOffset++;
                if (context.Team == 0 &&
                    (context.DirectionIndex & 1) != 0 &&
                    ring == 0 &&
                    legOffset == 1 &&
                    IsPassageOpen(context, 0))
                {
                    legOffset++;
                }
                traversalState = 1;
                firstTraversal = false;
            }

            if (outsideGrid &&
                QuadFullyOff(quadX, quadY))
            {
                traversalState = 0;
                while (ring < 3 &&
                       traversalState != 1)
                {
                    ring++;
                    var direction =
                        RingDirections[
                            context.DirectionIndex,
                            ring];
                    if (IsPassageOpen(
                            context,
                            direction))
                    {
                        var delta =
                            DirectionDelta(direction);
                        baseQuadX = context.OriginX +
                            delta.X;
                        baseQuadY = context.OriginY +
                            delta.Y;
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
                placed = TryPlaceAt(
                    context,
                    combatant,
                    quadX,
                    quadY,
                    baseQuadX,
                    baseQuadY,
                    ring,
                    occupied);
            }
        }
        while (!placed && !failed);

        return placed;
    }

    private bool TryPlaceAt(
        TeamPlacementContext context,
        CombatantState combatant,
        int quadX,
        int quadY,
        int baseOffsetX,
        int baseOffsetY,
        byte ring,
        HashSet<CombatPosition> occupied)
    {
        if (quadX is < 0 or > 10 ||
            quadY is < 0 or > 5 ||
            !context.Available[ring, quadY, quadX])
        {
            return false;
        }

        var rawX = quadX +
            baseOffsetX * 6 +
            baseOffsetY * 5 +
            22;
        var rawY = quadY +
            baseOffsetY * 5 +
            10;
        var iconSize =
            (byte)(combatant.Character.Appearance.IconDimensions & 0x07);
        if (iconSize == 0)
        {
            iconSize = 1;
        }
        var iconTiles = GridIconFootprint.GetTiles(
            new(rawX, rawY),
            iconSize);
        if (iconTiles.Count == 0)
        {
            return false;
        }

        foreach (var tile in iconTiles)
        {
            if (tile.X is < 0 or > CombatPosition.MaximumX ||
                tile.Y is < 0 or > CombatPosition.MaximumY)
            {
                return false;
            }
            var position = new CombatPosition(tile.X, tile.Y);
            if (occupied.Contains(position) ||
                arena.GetMovementCost(position) is null)
            {
                return false;
            }
        }

        // combatst.pas:787-791: a Removed creature is put out of play once
        // placed. Lines 775-776 and 790: a creature placed out of play gets
        // icon size 0 before BuildArenaArrays, so it never enters the
        // creature grid and later placements may share its cells.
        if (combatant.Character.Status == CreatureStatus.Removed)
        {
            combatant.Character.InPlay = false;
        }
        if (CombatCreatureGrid.OccupiesArena(combatant))
        {
            foreach (var tile in iconTiles)
            {
                occupied.Add(new(tile.X, tile.Y));
            }
        }
        combatant.MoveTo(new(rawX, rawY));
        context.Available[ring, quadY, quadX] = false;
        return true;
    }

    private bool IsPassageOpen(
        TeamPlacementContext context,
        int directionCount)
    {
        if (directionCount == 0)
        {
            for (var index = 1; index <= 3; index++)
            {
                if (IsPassageOpen(
                        context,
                        RingDirections[
                            context.DirectionIndex,
                            index]))
                {
                    return true;
                }
            }
            return false;
        }

        var direction =
            RingDirections[
                context.DirectionIndex,
                directionCount];
        return IsPassageOpen(context, direction);
    }

    private bool IsPassageOpen(
        TeamPlacementContext context,
        GridDirection direction)
    {
        if (overland)
        {
            return true;
        }
        var wallCellX = context.OriginX + partyX;
        var wallCellY = context.OriginY + partyY;
        return dungeon!.WallBetween(
            dungeonSource!,
            wallCellX,
            wallCellY,
            direction,
            partyY) !=
            DungeonArenaGenerator.WallSolid;
    }

    private static void InitializeAvailability(
        IReadOnlyList<TeamPlacementContext> contexts)
    {
        foreach (var context in contexts)
        {
            for (var ring = 0; ring <= 3; ring++)
            {
                var bandDirection = ring == 1
                    ? 4
                    : context.DirectionIndex;
                for (var y = 0; y < 6; y++)
                {
                    for (var x = 0; x < 11; x++)
                    {
                        var band =
                            PlacementBands[
                                bandDirection,
                                y];
                        context.Available[
                            ring,
                            y,
                            x] =
                            x >= band.First &&
                            x <= band.Last;
                    }
                }
            }
        }
    }

    private static int TeamDirection(
        GridDirection facing) =>
        ((int)facing / 2) % 4;

    private static CombatFacing InitialFacing(
        GridDirection partyFacing,
        CombatSide side)
    {
        var quadrant =
            QuadrantDirections[
                TeamDirection(partyFacing)];
        var direction = side == CombatSide.Enemy
            ? Opposite(quadrant)
            : quadrant;
        return (CombatFacing)direction;
    }

    private static GridDirection Opposite(
        GridDirection direction) =>
        (GridDirection)(((int)direction + 4) % 8);

    private static (int X, int Y) DirectionDelta(
        GridDirection direction) =>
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

    private static void ValidateFacing(
        GridDirection facing)
    {
        if (facing is GridDirection.Any or GridDirection.Center ||
            !Enum.IsDefined(facing))
        {
            throw new ArgumentOutOfRangeException(
                nameof(facing));
        }
    }

    private sealed class TeamPlacementContext(
        int team,
        int direction)
    {
        public int Team { get; } = team;
        public int DirectionIndex { get; } =
            direction;
        public int OriginX { get; set; }
        public int OriginY { get; set; }
        public byte PlacementRows { get; set; }
        public bool[,,] Available { get; } =
            new bool[4, 6, 11];
    }

    private sealed class ZeroRandom : IRandom
    {
        public int Next(
            int minimumInclusive,
            int maximumInclusive) =>
            minimumInclusive;
    }
}
