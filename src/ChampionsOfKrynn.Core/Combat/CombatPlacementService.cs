using Krynn.Core.Combat;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Combat;

public sealed class CombatPlacementService
{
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

    // The search is shared with Death Knights of Krynn (ModernGoldBox.Core.PlacementSearch).
    public static bool QuadFullyOff(int quadX, int quadY) =>
        PlacementSearch.QuadFullyOff(quadX, quadY);

    private bool FindPlacement(
        TeamPlacementContext context,
        CombatantState combatant,
        HashSet<CombatPosition> occupied) =>
        PlacementSearch.Find(
            new PlacementTeam(
                context.Team,
                context.DirectionIndex,
                context.OriginX,
                context.OriginY,
                context.PlacementRows,
                direction => IsPassageOpen(context, direction)),
            (quadX, quadY, baseX, baseY, ring) => TryPlaceAt(
                context,
                combatant,
                quadX,
                quadY,
                baseX,
                baseY,
                (byte)ring,
                occupied));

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
                            PlacementSearch.PlacementBands[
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

    private static GridDirection InitialFacing(
        GridDirection partyFacing,
        CombatSide side)
    {
        var quadrant =
            PlacementSearch.QuadrantDirections[
                TeamDirection(partyFacing)];
        var direction = side == CombatSide.Enemy
            ? Opposite(quadrant)
            : quadrant;
        return (GridDirection)direction;
    }

    private static GridDirection Opposite(
        GridDirection direction) =>
        (GridDirection)(((int)direction + 4) % 8);

    private static (int X, int Y) DirectionDelta(GridDirection direction) =>
        PlacementSearch.Delta(direction);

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
