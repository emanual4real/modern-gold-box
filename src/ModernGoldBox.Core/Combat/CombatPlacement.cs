namespace ModernGoldBox.Core.Combat;

/// <summary>A creature to place, as the placement rules see it.</summary>
/// <param name="Side">The side it fights on.</param>
/// <param name="InPlay">CoK <c>inPlay</c>, DKK <c>enabled</c>: only creatures in play size a side's formation and keep an icon.</param>
/// <param name="IconSize">1 to 4; any other size covers no cell.</param>
/// <param name="IsPartyMember">False past the party's size (CoK <c>nonPartyMember</c>, DKK <c>notPcNpc</c>).</param>
/// <param name="Index">Its place in the list it came from.</param>
/// <param name="LosesIcon">It gives up its icon once placed, without leaving a body (CoK's Removed status, combatst.pas:788-791; DKK
/// has no such status).</param>
public sealed record PlacementCreature(
    CombatSide Side,
    bool InPlay,
    byte IconSize,
    bool IsPartyMember,
    int Index = 0,
    bool LosesIcon = false);

/// <summary>What the fight is placed from (the inputs of combatst.pas PlaceAllCreatures).</summary>
/// <param name="Facing">The party's facing.</param>
/// <param name="MonsterDistance">zone1^.monsterDist.</param>
/// <param name="DirectionFlags">DKK GDVars.combatDirectionFlags: bits 0 to 3 are the directions monsters may come from. 0 in
/// CoK, whose script command has no such value (CS-4), so its monsters stay ahead of the party.</param>
/// <param name="Duel">GDVars.duelFlag.</param>
/// <param name="DemoMode">The computer plays the demo: <see cref="ICombatPolicy.DemoMonsterDistance"/> applies.</param>
/// <param name="Map">The dungeon map, for walls between placement rings; null outdoors, where nothing blocks a ring.</param>
/// <param name="PartyX">The party's map column.</param>
/// <param name="PartyY">The party's map row.</param>
public sealed record PlacementSettings(
    GridDirection Facing,
    int MonsterDistance,
    byte DirectionFlags = 0,
    bool Duel = false,
    bool DemoMode = false,
    IDungeonArenaSource? Map = null,
    int PartyX = 0,
    int PartyY = 0);

/// <summary>One creature after placement. A party member that found no square has <see cref="Placed"/> false.</summary>
/// <param name="IconSize">The icon's size in the arena; 0 for a creature without an icon.</param>
/// <param name="Facing">Northwest, east, southeast or west.</param>
public sealed record PlacedCreature(
    PlacementCreature Creature,
    bool Placed,
    int X,
    int Y,
    byte IconSize,
    GridDirection Facing);

/// <summary>A party member placed out of play: its body lies on the cell, over the terrain it covers.</summary>
public sealed record PlacedBody(PlacementCreature Creature, int X, int Y, byte CoveredTerrain);

/// <summary>The result of <see cref="CombatPlacement.PlaceAll"/>.</summary>
/// <param name="Creatures">Every creature that stays in the fight, in order.</param>
/// <param name="Removed">Creatures that were not party members and found no square (they leave the fight).</param>
/// <param name="Bodies">Bodies to lay on the arena, in order.</param>
public sealed record PlacementResult(
    IReadOnlyList<PlacedCreature> Creatures,
    IReadOnlyList<PlacementCreature> Removed,
    IReadOnlyList<PlacedBody> Bodies);

/// <summary>
/// Finds every creature its square on the arena (combatst.pas PlaceAllCreatures and TryPlaceAt: CoK 567-590 and 721-813, DKK
/// 527-550 and 677-819), over the square search of <see cref="PlacementSearch"/>. The arena is only read: the caller lays
/// the bodies. The source lays each as it goes, which places nobody differently, because corpse terrain can be entered in both
/// games, as the ground under the body could.
/// </summary>
// DECIDED (user, 2026-12-25, CS-4): DKK's routine for both games: monsters come from the directions the script allows.
public static class CombatPlacement
{
    public static PlacementResult PlaceAll(
        CombatArenaGrid arena,
        IReadOnlyList<PlacementCreature> creatures,
        PlacementSettings settings)
    {
        ArgumentNullException.ThrowIfNull(arena);
        ArgumentNullException.ThrowIfNull(creatures);
        ArgumentNullException.ThrowIfNull(settings);
        if (settings.Facing is < GridDirection.North or > GridDirection.NorthWest)
        {
            throw new ArgumentOutOfRangeException(nameof(settings), "The facing is a compass direction.");
        }
        ArgumentOutOfRangeException.ThrowIfNegative(settings.MonsterDistance, nameof(settings));

        return new Run(arena, settings).Execute(creatures);
    }

    private sealed class Run(CombatArenaGrid arena, PlacementSettings settings)
    {
        private readonly int savedFacing = (int)settings.Facing;
        private readonly bool[,,,] available = new bool[2, 4, 6, 11];
        private readonly int[] originX = new int[2];
        private readonly int[] originY = new int[2];
        private readonly int[] half = new int[2];
        private readonly int[] attemptLimit = new int[2];
        private readonly int[,] occupant = new int[CombatArenaGrid.Height, CombatArenaGrid.Width];
        private readonly DungeonArenaBuilder? walls = settings.Map is null
            ? null
            : new DungeonArenaBuilder(new FirstValue(), new DungeonArenaProfile(0, 0, 0, _ => false));

        private int facing = (int)settings.Facing;
        private int lastFacing = 255;

        public PlacementResult Execute(IReadOnlyList<PlacementCreature> creatures)
        {
            var count = new int[2];
            foreach (var creature in creatures)
            {
                // charhlp.pas CountTeams (CoK 1362-1374, DKK 1373-1384): only in-play creatures size a team's formation.
                if (creature.InPlay)
                {
                    count[(int)creature.Side]++;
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
                var plane = (int)creature.Side;
                var size = creature.IconSize;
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
                    // SOURCE DEFECT: DKK combatst.pas:766-769 loops forever when combatDirectionFlags is not 0 but
                    // has none of bits 0 to 3 set. C# cannot hang, so the monster keeps the party's facing, as
                    // when the flags are 0.
                    else
                    {
                        facing = savedFacing;
                    }
                    Prepare();
                }
                var direction = creature.Side == CombatSide.Enemy ? (facing + 4) % 8 : facing;
                var faces = PlacementSearch.QuadrantDirections[direction / 2];

                int x = 0, y = 0;
                var placed = false;
                // DECIDED (user, 2026-12-25, CS-5; DUEL CODE): DKK for both (DKK combatst.pas:778-779): a
                // creature out of play is not placed in a duel. CoK gives it a square (CoK combatst.pas:774-777). Unreachable: neither
                // game ever sets duelFlag (docs/dev/krynn/dkk/compare/combatst.md, "Duel code").
                if (!(settings.Duel && !creature.InPlay))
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
                    if (!creature.InPlay)
                    {
                        iconSize = 0;
                        if (creature.IsPartyMember)
                        {
                            bodies.Add(new PlacedBody(creature, x, y, CoveredTerrain(bodies, x, y)));
                        }
                    }
                    if (creature.LosesIcon)
                    {
                        iconSize = 0;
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
                    // (DKK combatst.pas:802-812), which nothing uses; here it has no position.
                    placedList.Add(new PlacedCreature(creature, false, 0, 0, 0, faces));
                }
            }
            return new PlacementResult(placedList, removed, bodies);
        }

        // DKK combatst.pas:PrepareCombatOccupancy, 695-731. CoK (735-763) does it once, for the one direction it has.
        private void Prepare()
        {
            var mode = settings.MonsterDistance == 0 && facing != savedFacing ? 1 : settings.MonsterDistance;
            if (settings.DemoMode && arena.Policy.DemoMonsterDistance is { } demoDistance)
            {
                mode = demoDistance;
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
                settings.Map is null ||
                // combatst.pas:WallBetween solid is 1.
                walls!.WallBetween(
                    settings.Map,
                    originX[plane] + settings.PartyX,
                    originY[plane] + settings.PartyY,
                    direction,
                    settings.PartyY) != DungeonArenaBuilder.WallSolid;

        // combatst.pas TryPlaceAt (CoK 567-590, DKK 527-550), with CbtMap.ProbeDirection (CoK cbtmap.pas:468-514, DKK 495-534) for the creature's cells.
        private bool TryPlaceAt(
            int plane, byte size, int slot, int quadX, int quadY, int baseX, int baseY, int ring, ref int x, ref int y)
        {
            if (quadX is < 0 or > 10 || quadY is < 0 or > 5 || !available[plane, ring, quadY, quadX])
            {
                return false;
            }
            x = quadX + baseX * 6 + baseY * 5 + 22;
            y = quadY + baseY * 5 + 10;

            // SOURCE DEFECT: DKK gdconsts.pas:1538 has icon sizes 1 to 4 only; a size of 5 to 7 reads past the table
            // (undefined). C# cannot read it, so such an icon covers no cell, like size 0.
            var tiles = size is >= 1 and <= 4 ? GridIconFootprint.GetTiles(new GridPoint(x, y), size) : [];
            foreach (var tile in tiles)
            {
                if (tile.X is < 0 or >= CombatArenaGrid.Width || tile.Y is < 0 or >= CombatArenaGrid.Height)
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

        // DKK cbtmap.pas:ResolveTerrain, 644-666: where a body already lies, the terrain it covers.
        private byte CoveredTerrain(List<PlacedBody> bodies, int x, int y) =>
            bodies.FindLast(body => body.X == x && body.Y == y)?.CoveredTerrain ?? arena.TerrainId(x, y);
    }

    private sealed class FirstValue : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) => minimumInclusive;
    }
}
