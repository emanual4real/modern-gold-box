using ModernGoldBox.Core.Characters;

namespace ModernGoldBox.Core.Combat;

/// <summary>
/// cbtmap.pas (DKK line numbers): the combat map rules without the drawing: CombatSlot, CombatCellX and CombatCellY, GetIconSize,
/// ViewCoordsValid, GetIconTileDelta, CalcGridDeltas, ResolveTerrain, IsValidCreatureLoc and the bookkeeping of CreatureDowned; and
/// charhlp.pas:ClampIconPosition.
/// </summary>
/// <param name="state">The fight (the arena, the clouds and the downed).</param>
/// <param name="creatures">GDVars.creatures: everyone in the fight, slot 1 first.</param>
/// <param name="movement">The footprint probe IsValidCreatureLoc uses.</param>
/// <param name="isNotPcNpc">combat.notPcNpc = 1: a monster or ally that the party's roster does not hold.</param>
// Unimplemented: CbtMap.BuildArenaArrays after a creature is placed or goes down, the scroll, the animation, the sound and the
// pauses of CreatureDowned (Music.SendSoundCommand, Blit, TextRend.PauseOnly), and the sound and pause when it is called outside a
// fight.
public sealed class CombatMap<TCreature>(
    ICombatField<TCreature> state, IReadOnlyList<TCreature> creatures, CombatMovement<TCreature> movement, Func<TCreature, bool> isNotPcNpc)
    where TCreature : CombatCreature
{
    private const byte CorpseTerrain = 31;
    private const byte Impassable = 255;

    // gdconsts.pas:1538-1542: sub-tile offsets by icon size 1..4, in each of four directions; a negative dx marks a tile the icon lacks.
    private static readonly (sbyte Dx, sbyte Dy)[][] IconDelta =
    [
        [(0, 0), (-1, -1), (-1, -1), (-1, -1)],
        [(0, 0), (0, 1), (-1, -1), (-1, -1)],
        [(0, 0), (1, 0), (-1, -1), (-1, -1)],
        [(0, 0), (1, 0), (0, 1), (1, 1)],
    ];

    private static readonly int[] DirectionX = [0, 1, 1, 1, 0, -1, -1, -1, 0];
    private static readonly int[] DirectionY = [-1, -1, 0, 1, 1, 1, 0, -1, 0];
    private static readonly int[] PatchDirection = [8, 2, 3, 4, 5, 6, 7, 0, 1];

    /// <summary>GDVars.arena^.ox, the arena column of the view's upper-left cell.</summary>
    public int ViewOriginX { get; set; }

    /// <summary>GDVars.arena^.oy.</summary>
    public int ViewOriginY { get; set; }

    /// <summary>GDVars.gridX[slot]: the view column of each creature's cell, index 0 for slot 1.</summary>
    public int[] GridX { get; private set; } = [];

    /// <summary>GDVars.gridY[slot].</summary>
    public int[] GridY { get; private set; } = [];

    /// <summary>CbtMap.CombatSlot: the creature's place in the fight, from 1; 0 when it is not in it.</summary>
    public byte CombatSlot(TCreature creature)
    {
        for (var index = 0; index < creatures.Count; index++)
        {
            if (ReferenceEquals(creatures[index], creature))
            {
                return (byte)(index + 1);
            }
        }

        return 0;
    }

    /// <summary>CbtMap.CombatCellX: the column of the creature's cell.</summary>
    public static int CombatCellX(TCreature creature) => creature.X;

    /// <summary>CbtMap.CombatCellY.</summary>
    public static int CombatCellY(TCreature creature) => creature.Y;

    /// <summary>CbtMap.GetIconSize: the size of the creature's icon, 0 when it is out of the arena.</summary>
    public static byte GetIconSize(TCreature creature) => creature.IconSize;

    /// <summary>CbtMap.ViewCoordsValid: a cell of the 7 by 7 view.</summary>
    public static bool ViewCoordsValid(int x, int y) => x is >= 0 and <= 6 && y is >= 0 and <= 6;

    /// <summary>
    /// CbtMap.GetIconTileDelta: the offset of tile <paramref name="index"/> (0..3) of an icon of the size, and whether the icon has it.
    /// </summary>
    // SOURCE DEFECT (C# requirement): cbtmap.pas:147-153 read GDConsts.iconDelta for a size outside 1..4 or an index outside 0..3 without a
    // check; those have no tile here.
    public static (bool HasTile, int Dx, int Dy) GetIconTileDelta(byte size, int index)
    {
        if (size is < 1 or > 4 || index is < 0 or > 3)
        {
            return (false, 0, 0);
        }

        var (dx, dy) = IconDelta[size - 1][index];
        return (dx >= 0, dx, dy);
    }

    /// <summary>CbtMap.CalcGridDeltas: each creature's view cell from its arena cell and the view's upper-left cell.</summary>
    public void CalcGridDeltas()
    {
        GridX = [.. creatures.Select(creature => creature.X - ViewOriginX)];
        GridY = [.. creatures.Select(creature => creature.Y - ViewOriginY)];
    }

    /// <summary>
    /// cbtacts.pas:FindCureTarget (1001-1047, CoK), DECIDED (user, 2026-12-24, CB-8f) for both games: over the eight cells round the
    /// caster's upper-left cell and then that cell, the hurt creature of its side with the fewest hit points (or the caster itself
    /// below half), unless a body that can be healed lies beside it and nobody found is below 8 hit points.
    /// </summary>
    // SOURCE DEFECT: cbtacts.pas:1030, a body under a cloud lies on cloud terrain, so it is passed over until the cloud clears.
    // Unimplemented: a body placed when the fight began has no creature here, so it is not considered.
    public TCreature? FindCureTarget(TCreature caster, IReadOnlyList<DownedBody<TCreature>> downed)
    {
        ReadOnlySpan<int> deltaX = [0, 1, 1, 1, 0, -1, -1, -1, 0];
        ReadOnlySpan<int> deltaY = [-1, -1, 0, 1, 1, 1, 0, -1, 0];
        TCreature? best = null;
        TCreature? body = null;
        var lowest = 255;
        for (var direction = 0; direction <= 8; direction++)
        {
            var x = caster.X + deltaX[direction];
            var y = caster.Y + deltaY[direction];
            var (slot, terrain) = GetArenaContents(x, y);
            if (slot > 0)
            {
                var target = creatures[slot - 1];
                var points = (Current: target.Character.CurrentHitPoints, Maximum: target.Character.MaximumHitPoints);
                if (target.Side == caster.Side && points.Current < points.Maximum
                    && (points.Current < lowest || (ReferenceEquals(target, caster) && points.Current < points.Maximum / 2)))
                {
                    best = target;
                    lowest = points.Current;
                }
            }
            else if (terrain == CorpseTerrain)
            {
                foreach (var lying in downed)
                {
                    if (lying.X == x && lying.Y == y && lying.Creature is { } creature
                        && creature.Character.Status is not (CreatureStatus.Dead or CreatureStatus.Stoned or CreatureStatus.Gone))
                    {
                        body = creature;
                    }
                }
            }
        }

        return lowest < 8 || body is null ? best : body;
    }

    /// <summary>
    /// CbtMap.GetArenaContents (288) with BuildArenaArrays' grid (269): the slot of the creature whose icon covers a cell (0 for none; the
    /// last such creature wins, as the grid is filled in slot order) and the cell's terrain; both 0 off the 50 by 25 arena.
    /// </summary>
    public (byte CreatureSlot, byte Terrain) GetArenaContents(int x, int y)
    {
        if (x is < 0 or > CombatArenaGrid.Width - 1 || y is < 0 or > CombatArenaGrid.Height - 1)
        {
            return (0, 0);
        }

        byte slot = 0;
        for (var index = 0; index < creatures.Count; index++)
        {
            var creature = creatures[index];
            if (creature.IconSize == 0)
            {
                continue;
            }

            for (var tile = 0; tile < 4; tile++)
            {
                var (has, dx, dy) = GetIconTileDelta(creature.IconSize, tile);
                if (has && creature.X + dx == x && creature.Y + dy == y)
                {
                    slot = (byte)(index + 1);
                }
            }
        }

        return (slot, state.Arena.TerrainId(x, y));
    }

    /// <summary>
    /// CbtMap.CombatIconVisible (336): whether the creature's icon shows in the 7 by 7 view, by the view cells of CalcGridDeltas. With
    /// <paramref name="whole"/> every tile must show; otherwise one is enough. False when the icon has no size.
    /// </summary>
    // DECIDED (user, 2026-12-23, Keep; the source's unset or out-of-range read gets a defined result in C#): cbtmap.pas:346 takes the slot of a creature not in the fight as 0 and reads arenaLoc[0]; such a
    // creature is not visible here.
    public bool CombatIconVisible(TCreature creature, bool whole)
    {
        var slot = CombatSlot(creature);
        if (slot == 0 || creature.IconSize == 0 || slot > GridX.Length)
        {
            return false;
        }

        var visible = true;
        for (var tile = 0; tile < 4; tile++)
        {
            var (has, dx, dy) = GetIconTileDelta(creature.IconSize, tile);
            if (!has)
            {
                continue;
            }

            if (!ViewCoordsValid(GridX[slot - 1] + dx, GridY[slot - 1] + dy))
            {
                visible = false;
                if (whole)
                {
                    return false;
                }
            }
            else
            {
                visible = true;
                if (!whole)
                {
                    return true;
                }
            }
        }

        return visible;
    }

    /// <summary>
    /// CbtMap.BuildViewBuffer (368) without the drawing: when the target cell lies farther than <paramref name="delta"/> from the view's
    /// centre (255 always), recentres the view on it, kept inside the arena (centre columns 3..46, rows 3..21), and recomputes the grid
    /// cells. True when the view moved.
    /// </summary>
    public bool ScrollViewTo(int x, int y, byte delta)
    {
        if (!CombatScroll.Moves(ViewOriginX, ViewOriginY, x, y, delta))
        {
            return false;
        }

        (ViewOriginX, ViewOriginY) = CombatScroll.Toward(ViewOriginX, ViewOriginY, x, y, delta);
        CalcGridDeltas();
        return true;
    }

    /// <summary>
    /// The view a fight opens on: its middle on the first creature of the list, the head of the party (CoK combatst.pas:853-854, DKK
    /// 850-851). As in the source, it is not kept inside the arena until the view next moves.
    /// </summary>
    public void CenterOnPartyHead()
    {
        if (creatures.Count > 0)
        {
            ShowOrigin(creatures[0].X - 3, creatures[0].Y - 3);
        }
    }

    /// <summary>Puts the view's upper-left cell there, as a flight that moved it leaves it.</summary>
    public void ShowOrigin(int x, int y)
    {
        (ViewOriginX, ViewOriginY) = (x, y);
        CalcGridDeltas();
    }

    /// <summary>charhlp.pas:ClampIconPosition (1111-): an arena position kept inside the arena.</summary>
    public static (int X, int Y) ClampIconPosition(int x, int y) =>
        (Math.Clamp(x, 0, CombatArenaGrid.Width - 1), Math.Clamp(y, 0, CombatArenaGrid.Height - 1));

    /// <summary>
    /// CbtMap.ResolveTerrain: the terrain of a cell as it lies under a cloud (the terrain that cloud covered) or a body (the terrain
    /// the body covers).
    /// </summary>
    public byte ResolveTerrain(int x, int y)
    {
        var terrain = state.Arena.TerrainId(x, y);
        if (IsCloud(terrain))
        {
            foreach (var cloud in state.Clouds)
            {
                for (var index = 0; index < cloud.CellCount; index++)
                {
                    if (cloud.Covered[index] && cloud.Cell(index).X == x && cloud.Cell(index).Y == y)
                    {
                        terrain = cloud.Under[index];
                    }
                }
            }
        }
        else if (terrain == CorpseTerrain)
        {
            foreach (var body in state.Bodies.Where(body => body.X == x && body.Y == y))
            {
                terrain = body.CoveredTerrain;
            }

            foreach (var body in state.Downed.Where(body => body.X == x && body.Y == y))
            {
                terrain = body.Terrain;
            }
        }

        return terrain;
    }

    // c_terr.pas: each game numbers its clouds for itself (CoK 30, DKK 29 and 28, Pool of Radiance 30).
    private bool IsCloud(byte terrain) =>
        state.Arena.Policy.SpecialTerrains is var special &&
        (terrain == special.StinkingCloud || terrain == special.Cloudkill);

    /// <summary>
    /// CbtMap.IsValidCreatureLoc: outside a fight any cell will do. In a fight the creature is put at the cell with its icon's size, and
    /// the cell is valid when nothing else stands on its footprint and the terrain there can be entered; otherwise its size goes to 0.
    /// A party creature that moves takes its body's record out of the downed and, where no other body lies, writes the terrain the body
    /// covered on the cell.
    /// </summary>
    // DECIDED (user, 2026-12-23, Keep; the source's unset or out-of-range read gets a defined result in C#): cbtmap.pas takes the slot of a creature that is not in the fight as 0 and writes arenaLoc[0]; such a
    // creature is just placed here.
    public bool IsValidCreatureLoc(TCreature creature, int x, int y, bool moving)
    {
        if (!state.InCombat)
        {
            return true;
        }

        creature.IconSize = (byte)(creature.Character.IconDimensions & 0x7F);
        creature.X = x;
        creature.Y = y;
        var probe = movement.Probe(creature, 8);
        if (probe.CreatureIndex != 0 || probe.Terrain == 0 || state.Arena.Policy.GetTerrain(probe.Terrain).MovementCost == Impassable)
        {
            creature.IconSize = 0;
            return false;
        }

        if (moving && !isNotPcNpc(creature))
        {
            var terrain = probe.Terrain;
            foreach (var body in state.Downed.Where(body => ReferenceEquals(body.Creature, creature)).ToList())
            {
                if (body.Terrain != CorpseTerrain)
                {
                    terrain = body.Terrain;
                }

                state.Downed.Remove(body);
            }

            var occupied = state.Downed.Any(body => body.Creature is not null && body.X == x && body.Y == y)
                || state.Bodies.Any(body => body.X == x && body.Y == y);
            if (!occupied)
            {
                state.Arena.SetTerrain(x, y, terrain);
            }
        }

        return true;
    }

    /// <summary>
    /// CbtMap.CreatureDowned in a fight: a creature already among the downed is left alone. A party creature is entered among the
    /// downed with the terrain under it and leaves a corpse on its cell (a cloud stays); then the creature's icon is taken off the arena
    /// and its initiative, movement and guard end. Outside a fight there is nothing to do but the sound and the pause.
    /// </summary>
    // DECIDED (user, 2026-12-23, Keep; the source's unset or out-of-range read gets a defined result in C#): gdvars.pas:392 GDVars.downed holds 8 records, but cbtmap.pas CreatureDowned adds one without checking the count (it
    // writes past the array at 8 and above); the list here has no limit.
    /// <summary>Whether CreatureDowned has anything to do: the fight is on.</summary>
    public bool IsInFight => state.InCombat;

    public void CreatureDowned(TCreature creature)
    {
        if (!state.InCombat)
        {
            return;
        }

        if (state.Downed.Any(body => ReferenceEquals(body.Creature, creature)))
        {
            return;
        }

        if (!isNotPcNpc(creature))
        {
            var x = creature.X;
            var y = creature.Y;
            var terrain = ResolveTerrain(x, y);
            if (!IsCloud(state.Arena.TerrainId(x, y)))
            {
                state.Arena.SetTerrain(x, y, CorpseTerrain);
            }

            state.Downed.Add(new DownedBody<TCreature>(creature, x, y, terrain));
        }

        creature.IconSize = 0;
        creature.Initiative = 0;
        creature.Movement = 0;
        creature.Guarding = false;
    }

    /// <summary>Shows "is bandaged" for the creature <see cref="BandageDying"/> bandaged.</summary>
    public Action<TCreature>? Bandaged { get; set; }

    /// <summary>
    /// CharHlp.BandageDying (charhlp.pas:1635-): whether a party creature of the player's side lies dying; with <paramref name="apply"/>
    /// the first of them is bandaged: it becomes unconscious and stops dying.
    /// </summary>
    public bool BandageDying(bool apply)
    {
        var found = false;
        foreach (var creature in creatures)
        {
            if (!isNotPcNpc(creature) && creature.Side == CombatSide.Player && creature.Character.Status == CreatureStatus.Dying)
            {
                found = true;
                if (apply)
                {
                    creature.Character.Status = CreatureStatus.Unconscious;
                    creature.DyingTurns = 0;
                    Bandaged?.Invoke(creature);
                    apply = false;
                }
            }
        }

        return found;
    }
}
