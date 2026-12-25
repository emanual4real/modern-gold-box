using DeathKnightsOfKrynn.Core.Characters;
using ModernGoldBox.Core;

namespace DeathKnightsOfKrynn.Core.Combat;

/// <summary>A creature to place; <see cref="IsPartyMember"/> is false past the party's size (combat.notPcNpc = 1). <see cref="Index"/> is its place in the list it came from.</summary>
public sealed record PlacementCreature(DeathKnightsCharacter Character, bool IsPartyMember, int Index = 0)
{
    public int Side => Character.Combat.Side;
}

/// <summary>What the fight is placed from (combatst.pas:PlaceAllCreatures's inputs).</summary>
/// <param name="Facing">The party's map facing: 0 north, 2 east, 4 south, 6 west.</param>
/// <param name="MonsterDistance">GDVars.zone1^.monsterDist.</param>
/// <param name="DirectionFlags">GDVars.combatDirectionFlags: bits 0 to 3 are the directions monsters may come from.</param>
/// <param name="Duel">GDVars.duelFlag.</param>
/// <param name="DemoMode">GDVars.demoMode.</param>
/// <param name="Overland">True on the overland map, where no wall blocks a ring.</param>
/// <param name="Map">The dungeon map, for walls between placement rings; null overland.</param>
/// <param name="PartyX">The party's map column.</param>
/// <param name="PartyY">The party's map row.</param>
public sealed record PlacementSettings(
    int Facing,
    int MonsterDistance,
    byte DirectionFlags,
    bool Duel,
    bool DemoMode,
    bool Overland,
    IDungeonArenaSource? Map = null,
    int PartyX = 0,
    int PartyY = 0);

/// <summary>One creature after placement. A party member that found no square has <see cref="Placed"/> false.</summary>
/// <param name="IconSize">The icon's size in the arena; 0 for a body or a creature that is not placed.</param>
/// <param name="Facing">combat.direction: 7, 2, 3 or 6 (northwest, east, southeast, west).</param>
public sealed record PlacedCreature(
    PlacementCreature Creature,
    bool Placed,
    int X,
    int Y,
    byte IconSize,
    GridDirection Facing);

/// <summary>A party member placed disabled: its body lies on the cell, over the terrain it covers.</summary>
public sealed record PlacedBody(PlacementCreature Creature, int X, int Y, byte CoveredTerrain);

/// <summary>The result of <see cref="CombatPlacement.PlaceAll"/>.</summary>
/// <param name="Creatures">Every creature that stays in the fight, in order.</param>
/// <param name="Removed">Creatures that were not party members and found no square (they leave the fight).</param>
/// <param name="Bodies">Bodies laid on the arena, in order.</param>
public sealed record PlacementResult(
    IReadOnlyList<PlacedCreature> Creatures,
    IReadOnlyList<PlacementCreature> Removed,
    IReadOnlyList<PlacedBody> Bodies);

/// <summary>
/// Places every creature on the arena (combatst.pas:PlaceAllCreatures with PrepareCombatOccupancy and TryPlaceAt,
/// lines 510-819). The square search is shared with Champions of Krynn (<see cref="PlacementSearch"/>); the rest is
/// DKK's: monsters come from the directions the script allows (CS-4), and a disabled member of a duel is not placed
/// (CS-5), both decided to follow DKK (docs/krynn/dkk/compare/combatst.md).
/// </summary>
public static class CombatPlacement
{
    // c_terr.pas: the terrain a body lies on (TERRAIN_CORPSE).
    private const byte CorpseTerrain = 31;

    private static readonly GridDirection[] HalfDirections =
        [GridDirection.NorthWest, GridDirection.East, GridDirection.SouthEast, GridDirection.West];

    /// <summary>
    /// Places the creatures. The arena is changed: each body's cell becomes terrain 31.
    /// </summary>
    public static PlacementResult PlaceAll(CombatArena arena, IReadOnlyList<PlacementCreature> creatures, PlacementSettings settings)
    {
        ArgumentNullException.ThrowIfNull(arena);
        ArgumentNullException.ThrowIfNull(creatures);
        ArgumentNullException.ThrowIfNull(settings);
        if (settings.Facing is not (0 or 2 or 4 or 6))
        {
            throw new ArgumentOutOfRangeException(nameof(settings), "The facing is 0, 2, 4 or 6.");
        }
        if (!settings.Overland && settings.Map is null)
        {
            throw new ArgumentException("Dungeon placement needs the map.", nameof(settings));
        }

        return new Run(arena, settings).Execute(creatures);
    }

    private sealed class Run(CombatArena arena, PlacementSettings settings)
    {
        private readonly int savedFacing = settings.Facing;
        private readonly bool[,,,] available = new bool[2, 4, 6, 11];
        private readonly int[] originX = new int[2];
        private readonly int[] originY = new int[2];
        private readonly int[] half = new int[2];
        private readonly int[] attemptLimit = new int[2];
        private readonly int[,] occupant = new int[CombatArena.Height, CombatArena.Width];
        private readonly DungeonArenaBuilder? walls = settings.Map is null
            ? null
            : new DungeonArenaBuilder(new FirstValue(), new DungeonArenaProfile(0, 0, 0, _ => false));

        private int facing = settings.Facing;
        private int lastFacing = 255;

        public PlacementResult Execute(IReadOnlyList<PlacementCreature> creatures)
        {
            var count = new int[2];
            foreach (var creature in creatures)
            {
                // charhlp.pas:CountTeams, 1373-1384: only enabled creatures size a team's formation.
                if (creature.Character.Enabled)
                {
                    count[creature.Side]++;
                }
            }
            attemptLimit[0] = (count[0] + 1) / 2;
            var directions = settings.DirectionFlags is var flags && (flags & 0x0F) == 0
                ? 1
                : ((flags & 1) + (flags >> 1 & 1) + (flags >> 2 & 1) + (flags >> 3 & 1));
            var bitCount = directions * 2;
            attemptLimit[1] = (count[1] + bitCount - 1) / bitCount;
            Prepare();

            var placedList = new List<PlacedCreature>();
            var removed = new List<PlacementCreature>();
            var bodies = new List<PlacedBody>();
            var rotation = 0;
            var slot = 0;
            foreach (var creature in creatures)
            {
                slot++;
                var plane = creature.Side;
                var size = (byte)(creature.Character.Appearance.IconDimensions & 0x07);
                if (settings.DirectionFlags != 0)
                {
                    if (plane == 0)
                    {
                        facing = savedFacing;
                    }
                    else if ((settings.DirectionFlags & 0x0F) != 0)
                    {
                        do
                        {
                            rotation = (rotation + 1) & 3;
                        }
                        while (((1 << rotation) & settings.DirectionFlags) == 0);
                        facing = rotation * 2;
                    }
                    // SOURCE DEFECT: combatst.pas:766-769 loops forever when combatDirectionFlags is not 0 but
                    // has none of bits 0 to 3 set. C# cannot hang, so the monster keeps the party's facing, as
                    // when the flags are 0.
                    else
                    {
                        facing = savedFacing;
                    }
                    Prepare();
                }
                var direction = creature.Side == 1 ? (facing + 4) % 8 : facing;
                var faces = HalfDirections[direction / 2];

                int x = 0, y = 0;
                var placed = false;
                // DECIDED (user, 2026-12-25, CS-5; DUEL CODE): DKK for both (combatst.pas:778-779): a disabled member of a duel is
                // not placed. Unreachable: duelFlag is never set (see ScriptMachine.DuelFlag).
                if (!(settings.Duel && !creature.Character.Enabled))
                {
                    placed = PlacementSearch.Find(
                        new PlacementTeam(
                            plane,
                            half[plane],
                            originX[plane],
                            originY[plane],
                            attemptLimit[plane],
                            IsPassageOpen(plane)),
                        (quadX, quadY, baseX, baseY, ring) =>
                            TryPlaceAt(plane, size, slot, quadX, quadY, baseX, baseY, ring, ref x, ref y));
                }

                if (placed)
                {
                    var iconSize = size;
                    if (!creature.Character.Enabled)
                    {
                        iconSize = 0;
                        if (creature.IsPartyMember)
                        {
                            bodies.Add(new PlacedBody(creature, x, y, ResolveTerrain(bodies, x, y)));
                            arena.SetTerrain(x, y, CorpseTerrain);
                        }
                    }
                    Mark(slot, iconSize, x, y);
                    placedList.Add(new PlacedCreature(creature, true, x, y, iconSize, faces));
                }
                else if (!creature.IsPartyMember)
                {
                    removed.Add(creature);
                    slot--;
                }
                else
                {
                    // The source leaves the unplaced party member's last tried cell in its record
                    // (combatst.pas:802-812), which nothing uses; here it has no position.
                    placedList.Add(new PlacedCreature(creature, false, 0, 0, 0, faces));
                }
            }
            return new PlacementResult(placedList, removed, bodies);
        }

        // combatst.pas:PrepareCombatOccupancy, 695-731.
        private void Prepare()
        {
            var mode = settings.MonsterDistance == 0 && facing != savedFacing ? 1 : settings.MonsterDistance;
            if (settings.DemoMode)
            {
                mode = 2;
            }
            if (facing == lastFacing)
            {
                return;
            }
            lastFacing = facing;
            half[0] = facing / 2;
            var delta = PlacementSearch.Delta((GridDirection)facing);
            originX[1] = delta.X * mode + originX[0];
            originY[1] = delta.Y * mode + originY[0];
            half[1] = (facing + 4) % 8 / 2;
            for (var plane = 0; plane < 2; plane++)
            {
                for (var group = 0; group < 4; group++)
                {
                    var selection = group == 1 ? 4 : half[plane];
                    for (var row = 0; row < 6; row++)
                    {
                        var band = PlacementSearch.PlacementBands[selection, row];
                        for (var column = 0; column < 11; column++)
                        {
                            available[plane, group, row, column] = !(band.First > column || band.Last < column);
                        }
                    }
                }
            }
        }

        private Func<GridDirection, bool> IsPassageOpen(int plane) =>
            direction =>
                settings.Overland ||
                // combatst.pas:WallBetween solid is 1.
                walls!.WallBetween(
                    settings.Map!,
                    originX[plane] + settings.PartyX,
                    originY[plane] + settings.PartyY,
                    direction,
                    settings.PartyY) != DungeonArenaBuilder.WallSolid;

        // combatst.pas:TryPlaceAt, 527-550, with CbtMap.ProbeDirection (cbtmap.pas:495-535) for the creature's cells.
        private bool TryPlaceAt(
            int plane, byte size, int slot, int quadX, int quadY, int baseX, int baseY, int ring, ref int x, ref int y)
        {
            if (quadX is < 0 or > 10 || quadY is < 0 or > 5 || !available[plane, ring, quadY, quadX])
            {
                return false;
            }
            x = quadX + baseX * 6 + baseY * 5 + 22;
            y = quadY + baseY * 5 + 10;

            // SOURCE DEFECT: gdconsts.pas:1538 has icon sizes 1 to 4 only; a size of 5 to 7 reads past the table
            // (undefined). C# cannot read it, so such an icon covers no cell, like size 0.
            var tiles = size is >= 1 and <= 4 ? GridIconFootprint.GetTiles(new GridPoint(x, y), size) : [];
            foreach (var tile in tiles)
            {
                if (tile.X is < 0 or >= CombatArena.Width || tile.Y is < 0 or >= CombatArena.Height)
                {
                    return false;
                }
                var other = occupant[tile.Y, tile.X];
                if (other != 0 && other != slot)
                {
                    return false;
                }
                if (!arena.Terrain(tile.X, tile.Y).IsPassable)
                {
                    return false;
                }
            }
            available[plane, ring, quadY, quadX] = false;
            return true;
        }

        // cbtmap.pas:BuildArenaArrays: a creature with an icon marks its cells.
        private void Mark(int slot, byte size, int x, int y)
        {
            if (size is < 1 or > 4)
            {
                return;
            }
            foreach (var tile in GridIconFootprint.GetTiles(new GridPoint(x, y), size))
            {
                occupant[tile.Y, tile.X] = slot;
            }
        }

        // cbtmap.pas:ResolveTerrain, 644-666: a corpse cell shows the terrain its body covers.
        private byte ResolveTerrain(List<PlacedBody> bodies, int x, int y)
        {
            var terrain = arena.TerrainId(x, y);
            if (terrain == CorpseTerrain)
            {
                foreach (var body in bodies)
                {
                    if (body.X == x && body.Y == y)
                    {
                        terrain = body.CoveredTerrain;
                    }
                }
            }
            return terrain;
        }
    }

    private sealed class FirstValue : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) => minimumInclusive;
    }
}
