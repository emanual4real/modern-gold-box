using ModernGoldBox.Core.Combat;

namespace ModernGoldBox.Presentation;

/// <summary>The pictures the arena view draws, as the game loads them; one the game does not have is null, and a damaged one throws an I/O or data error.</summary>
public interface ICombatArt
{
    IconImage? LoadCombatPose(byte cell, byte half);

    IconImage? LoadCombatOverlay(byte code);
}

/// <summary>
/// The arena of a fight (cbtmap.pas): the 7 by 7 cells of the view, each a 24 by 24 tile, with the creatures' icons on them
/// (DrawTerrainCell, ScrollView, MapTiles.DrawIconAnimSprite), and the missiles, bursts, flashes, falls and steps shown over them. The
/// line numbers are DKK's. The game draws the frame round the view and loads the tiles and icons.
/// </summary>
public abstract class CombatView<TCreature>(ICombatArt art)
    where TCreature : CombatCreature
{
    /// <summary>The view's upper-left corner in pixels: the combat frame's one-cell border.</summary>
    public const int Left = 8;
    public const int Top = 8;
    public const int Cells = 7;
    public const int TilePixels = 24;
    public const int ViewPixels = Cells * TilePixels;

    // gdconsts.pas:terrain codes 255 draw nothing.
    private const byte NoTile = 255;

    private readonly Dictionary<TCreature, IconImage[]> icons = [];
    private readonly Dictionary<byte, IconImage?> overlays = [];

    /// <summary>The creatures drawn in their second pose (maptiles.pas:DrawIconAnimSprite, frame 1): the attackers and casters of the moment.</summary>
    public IReadOnlyCollection<TCreature> Posed { get; set; } = [];

    /// <summary>
    /// Creatures that went down in the turn just worked out and whose falling picture has not been shown yet. cbtmap.pas:CreatureDowned (552-587) leaves the
    /// icon on its cell, and the corpse off it, until the fall has been drawn; the port works a turn out first, so these are drawn as they stood.
    /// </summary>
    public HashSet<TCreature> Dying { get; } = [];
    private IReadOnlyList<byte[]> tiles = [];

    /// <summary>A step the player takes is heard.</summary>
    public void PlayStep() => Sound?.Invoke(StepSound);

    /// <summary>The terrain drawn for a cell that holds none (C_Terr).</summary>
    protected abstract byte OutsideTerrain { get; }

    /// <summary>The sound of one step of a creature.</summary>
    protected abstract ushort StepSound { get; }

    /// <summary>The command that cuts a sound off as its animation ends, for a game that does so; 0 sends none.</summary>
    protected virtual ushort QuietSound => 0;

    /// <summary>A flight, burst or flash is over.</summary>
    public void EndSound()
    {
        if (QuietSound != 0)
        {
            Sound?.Invoke(QuietSound);
        }
    }

    /// <summary>True when the cell's number is one of the terrain table's, so that its tile can be drawn.</summary>
    protected virtual bool HasTerrain(byte terrain, ICombatPolicy policy) => terrain != 0 && terrain <= policy.TerrainCount;

    /// <summary>True when the terrain is drawn as the terrain beneath it with its own picture over it: a cloud or a body.</summary>
    protected abstract bool HasOverlay(byte terrain);

    /// <summary>
    /// The start of a fight on screen (charhlp.pas:DisplayCombatInterface): the tiles and each creature's icon are loaded, the game draws its
    /// frame, and the view is recentred on its middle (ScrollView(ox + 3, oy + 3, 255)).
    /// </summary>
    protected void Open(IndexedCanvas canvas, ICombatScene<TCreature> fight, IReadOnlyList<byte[]> tileSet, Func<int, IconImage[]> loadIcon, Action drawFrame)
    {
        tiles = tileSet;
        icons.Clear();
        overlays.Clear();
        for (var slot = 0; slot < fight.Creatures.Count; slot++)
        {
            icons[fight.Creatures[slot]] = loadIcon(slot);
        }
        drawFrame();
        fight.Map.ScrollViewTo(fight.Map.ViewOriginX + 3, fight.Map.ViewOriginY + 3, 255);
        Draw(canvas, fight);
    }

    /// <summary>Music.SendSoundCommand: told each sound as its picture shows (a missile, a burst, a step); none when null.</summary>
    public Action<ushort>? Sound { get; set; }

    private FlightPath? flight;
    private int flightStep;
    private CombatMovingIconPlan? walk;
    private double flightClock;
    private readonly Dictionary<(byte, byte), IconImage?> poses = [];

    /// <summary>True while a missile is in flight (<see cref="BeginFlight"/> to the last <see cref="AdvanceFlight"/>).</summary>
    public bool Flying => flight is not null;

    /// <summary>
    /// charhlp.pas:CombatAnimateMovingIcon (1081-1252): starts a missile on its way. The view is centred between the ends when one is out of it
    /// and they are within 6 cells of each other, and otherwise goes with the icon.
    /// </summary>
    public void BeginFlight(IndexedCanvas canvas, ICombatScene<TCreature> fight, FlightPath missile)
    {
        flight = missile;
        flightStep = 0;
        flightClock = 0;
        ring = 0;
        foreach (var sound in missile.Sounds)
        {
            Sound?.Invoke(sound);
        }
        bursting = false;
        if (missile.Positions.Count == 0)
        {
            if (missile.Burst is null)
            {
                // A spell on the caster's own cell or a short way off (Prayer): the sound goes out, and no bolt flies (magic.pas:1036-1041).
                flight = null;
                return;
            }
            // A burst on the caster's own cell: no flight before it.
            StartBurst(canvas, fight, missile.Burst);
            return;
        }
        var map = fight.Map;
        var first = missile.Positions[0];
        var last = missile.Positions[^1];
        // charhlp.pas:CombatAnimateMovingIcon (DKK 1081-1252): the view goes with the icon along a shot it cannot hold.
        walk = CombatMovingIconAnimation.Plan(
            new(first.X / FlightPath.Thirds, first.Y / FlightPath.Thirds),
            new(last.X / FlightPath.Thirds, last.Y / FlightPath.Thirds),
            (byte)missile.Frames.Count,
            (byte)missile.Pace,
            map.ViewOriginX,
            map.ViewOriginY);
        if (walk.Frames.Count > 0)
        {
            map.ShowOrigin(walk.Frames[0].ViewOriginX, walk.Frames[0].ViewOriginY);
        }
        Draw(canvas, fight);
    }

    /// <summary>
    /// Plays the flight on: the icon is drawn at each step, over the view of that step, and held for the weapon's pace. Returns true while
    /// the flight goes on; after its last step the view is redrawn without the icon.
    /// </summary>
    public bool AdvanceFlight(IndexedCanvas canvas, ICombatScene<TCreature> fight, double milliseconds)
    {
        if (flight is not { } missile)
        {
            return false;
        }
        flightClock += milliseconds;
        // A burst on the caster's own cell has no flight, and so no plan, before it.
        if (bursting)
        {
            return AdvanceBurst(canvas, fight, missile);
        }
        if (walk is not { } plan)
        {
            return false;
        }
        var moved = false;
        while (flightStep < plan.Frames.Count && (flightStep == 0 || flightClock >= plan.Frames[flightStep - 1].DelayMilliseconds))
        {
            if (flightStep > 0)
            {
                flightClock -= plan.Frames[flightStep - 1].DelayMilliseconds;
            }
            flightStep++;
            moved = true;
        }
        if (!moved && flightStep >= plan.Frames.Count && (flightStep == 0 || flightClock >= plan.Frames[^1].DelayMilliseconds))
        {
            fight.Map.ShowOrigin(plan.FinalOriginX, plan.FinalOriginY);
            if (missile.Burst is { } burstAtEnd)
            {
                StartBurst(canvas, fight, burstAtEnd);
                return true;
            }
            flight = null;
            EndSound();
            Draw(canvas, fight);
            return false;
        }
        if (moved)
        {
            DrawFlight(canvas, fight, missile, plan.Frames[flightStep - 1]);
        }
        return true;
    }

    /// <summary>
    /// charhlp.pas:PrintNameStringAnim (1266-1305): one frame of the flash drawn over a creature, animation slot <paramref name="cell"/> (22 for
    /// an effect, 24 for damage) turned through its four facings. The view is scrolled to the creature first when it is out of it.
    /// </summary>
    public void DrawFlash(IndexedCanvas canvas, ICombatScene<TCreature> fight, TCreature creature, byte cell, int frame)
    {
        var map = fight.Map;
        var (x, y) = At(creature);
        if (HeldAt(creature) is null ? !map.CombatIconVisible(creature, true) : !InView(map, x, y))
        {
            map.ScrollViewTo(x, y, 3);
        }
        Draw(canvas, fight);
        var picture = FlightPath.Spinning(cell)[frame % 4];
        var pose = FlashPose(picture);
        if (pose is null)
        {
            return;
        }
        DrawClipped(
            canvas,
            picture.Mirror ? Mirror(pose) : pose.Pixels,
            pose.Width,
            pose.Height,
            Left + (x - map.ViewOriginX) * TilePixels,
            Top + (y - map.ViewOriginY) * TilePixels);
    }

    /// <summary>
    /// cbtmap.pas:CreatureDowned (551-561): frame 0 to 8 of the falling picture (animation slot 23, its two poses in turn) over the cell the
    /// creature stood on.
    /// </summary>
    public void DrawDown(IndexedCanvas canvas, ICombatScene<TCreature> fight, TCreature creature, int frame, byte size)
    {
        var map = fight.Map;
        var (x, y) = At(creature);
        if (HeldAt(creature) is null ? !map.CombatIconVisible(creature, true) : !InView(map, x, y))
        {
            map.ScrollViewTo(x, y, 3);
        }
        Draw(canvas, fight);
        if (FlashPose(new MissileFrame(23, (byte)(frame % 2), false)) is { } pose)
        {
            // cbtmap.pas:562-569: the picture is blitted on every tile of the icon's footprint (GetIconTileDelta), so a two-cell creature
            // shows it on both cells. A size of 0 (no footprint) falls back to the creature's own cell.
            var tiles = 0;
            for (var tile = 0; tile < 4; tile++)
            {
                var (has, dx, dy) = CombatMap<TCreature>.GetIconTileDelta(size, tile);
                if (!has)
                {
                    continue;
                }
                tiles++;
                DrawClipped(canvas, pose.Pixels, pose.Width, pose.Height, Left + (x + dx - map.ViewOriginX) * TilePixels, Top + (y + dy - map.ViewOriginY) * TilePixels);
            }
            if (tiles == 0)
            {
                DrawClipped(canvas, pose.Pixels, pose.Width, pose.Height, Left + (x - map.ViewOriginX) * TilePixels, Top + (y - map.ViewOriginY) * TilePixels);
            }
        }
    }

    private IconImage? FlashPose(MissileFrame frame)
    {
        if (!poses.TryGetValue((frame.Cell, frame.Half), out var pose))
        {
            try
            {
                pose = art.LoadCombatPose(frame.Cell, frame.Half);
            }
            catch (Exception exception) when (exception is InvalidDataException or KeyNotFoundException or EndOfStreamException or IOException)
            {
                // A missing or damaged picture is left out; the flash is not drawn.
                pose = null;
            }
            poses[(frame.Cell, frame.Half)] = pose;
        }
        return pose;
    }

    private bool bursting;
    private int ring;
    private readonly Random scatter = new();

    /// <summary>The pause between the rings of a burst.</summary>
    // PORT DEFECT: charhlp.pas:ScatterCombatIcon (1808-1853) draws a ring and goes on at once; each ring is held a moment so it can be seen.
    public const double RingMilliseconds = 60;

    // charhlp.pas:1822-1830: the view is centred on the target cell, and the pictures are strewn round it.
    private void StartBurst(IndexedCanvas canvas, ICombatScene<TCreature> fight, ScatterBurst burst)
    {
        bursting = true;
        ring = 0;
        flightClock = RingMilliseconds;
        Sound?.Invoke(burst.Sound);
        fight.Map.ScrollViewTo(burst.X, burst.Y, 255);
        Draw(canvas, fight);
    }

    // charhlp.pas:1832-1850: ring after ring of Trunc(Cos(angle) * ring) and Trunc(Sin(angle) * ring) in thirds of a cell, 2 * ring - 1 pictures
    // each, chosen of the four of the slot; one that falls outside the 9 thirds about the middle is left out.
    private bool AdvanceBurst(IndexedCanvas canvas, ICombatScene<TCreature> fight, FlightPath missile)
    {
        var burst = missile.Burst!;
        var rings = burst.Radius * FlightPath.Thirds + 1;
        while (flightClock >= RingMilliseconds)
        {
            flightClock -= RingMilliseconds;
            if (ring >= rings)
            {
                flight = null;
                EndSound();
                bursting = false;
                fight.Map.ScrollViewTo(burst.X, burst.Y, 255);
                Draw(canvas, fight);
                return false;
            }
            ring++;
            var offsetX = burst.X < 3 ? (burst.X - 3) * 3 : burst.X > 46 ? (burst.X - 49 + 3) * 3 : 0;
            var offsetY = burst.Y < 3 ? (burst.Y - 3) * 3 : burst.Y > 21 ? (burst.Y - 24 + 3) * 3 : 0;
            for (var point = ring * 2 - 2; point >= 0; point--)
            {
                var angle = scatter.NextDouble() * 2 * Math.PI;
                var drawX = (int)(Math.Cos(angle) * ring) + offsetX;
                var drawY = (int)(Math.Sin(angle) * ring) + offsetY;
                if (drawX is < -9 or > 9 || drawY is < -9 or > 9)
                {
                    continue;
                }
                // charhlp.pas:1818-1821: the four pictures are (0, normal), (0, mirrored), (1, normal), (1, mirrored).
                var pick = scatter.Next(4);
                var pose = FlashPose(new MissileFrame(burst.Cell, (byte)(pick / 2), pick % 2 == 1));
                if (pose is null)
                {
                    continue;
                }
                DrawClipped(
                    canvas,
                    pick % 2 == 1 ? Mirror(pose) : pose.Pixels,
                    pose.Width,
                    pose.Height,
                    Left + (drawX + 9) * (TilePixels / FlightPath.Thirds),
                    Top + (drawY + 9) * (TilePixels / FlightPath.Thirds));
            }
        }
        return true;
    }

    private static bool InView(CombatMap<TCreature> map, int x, int y) =>
        x - map.ViewOriginX is >= 0 and < Cells && y - map.ViewOriginY is >= 0 and < Cells;

    private void DrawFlight(IndexedCanvas canvas, ICombatScene<TCreature> fight, FlightPath missile, CombatMovingIconFrame blit)
    {
        fight.Map.ShowOrigin(blit.ViewOriginX, blit.ViewOriginY);
        Draw(canvas, fight);
        var frame = missile.Frames[blit.Frame % missile.Frames.Count];
        if (!poses.TryGetValue((frame.Cell, frame.Half), out var pose))
        {
            try
            {
                pose = art.LoadCombatPose(frame.Cell, frame.Half);
            }
            catch (Exception exception) when (exception is InvalidDataException or KeyNotFoundException or EndOfStreamException or IOException)
            {
                // A missing or damaged picture is left out; the flight is not drawn.
                pose = null;
            }
            poses[(frame.Cell, frame.Half)] = pose;
        }
        if (pose is null)
        {
            return;
        }
        var pixelX = Left + blit.PixelX * (TilePixels / FlightPath.Thirds);
        var pixelY = Top + blit.PixelY * (TilePixels / FlightPath.Thirds);
        DrawClipped(canvas, frame.Mirror ? Mirror(pose) : pose.Pixels, pose.Width, pose.Height, pixelX, pixelY);
    }

    /// <summary>cbtmap.pas:ScrollView (418-444) toward a creature: the view moves when it is more than <paramref name="delta"/> cells from the middle.</summary>
    public void ScrollTo(IndexedCanvas canvas, ICombatScene<TCreature> fight, TCreature creature, byte delta = 3)
    {
        fight.Map.ScrollViewTo(creature.X, creature.Y, delta);
        Draw(canvas, fight);
    }

    /// <summary>A cue that moves the view (<see cref="CombatCue{TCreature}.Focus"/>).</summary>
    public void Focus(IndexedCanvas canvas, ICombatScene<TCreature> fight, CombatCue<TCreature> cue)
    {
        if (cue.Focus is { } focus &&
            CombatScroll.Moves(fight.Map.ViewOriginX, fight.Map.ViewOriginY, focus.X, focus.Y, focus.Within) &&
            fight.Map.ScrollViewTo(focus.X, focus.Y, focus.Delta))
        {
            Draw(canvas, fight);
        }
    }

    private readonly Queue<MoveStep<TCreature>> steps = new();
    private MoveStep<TCreature>? stepping;
    private double stepClock;

    /// <summary>The pause between the steps of a creature shown crossing the arena.</summary>
    // PORT DEFECT: cbtacts.pas:CombatMoveCreature (425-472) draws a step and goes on at once, the step sound and the drawing being its time;
    // the sound is played in the background here, so each step is held a moment.
    public const double StepMilliseconds = 120;

    /// <summary>True while steps wait to be shown.</summary>
    public bool Stepping => stepping is not null || steps.Count > 0;

    /// <summary>The move line of the step being shown (<see cref="MoveStep{TCreature}.MovesLeft"/>).</summary>
    public int? MovesShown => stepping?.MovesLeft;

    /// <summary>Queues the steps a creature made (cbtacts.pas:CombatMoveCreature) to be shown one at a time.</summary>
    public void QueueSteps(IEnumerable<MoveStep<TCreature>> moves)
    {
        foreach (var move in moves)
        {
            steps.Enqueue(move);
        }
    }

    /// <summary>
    /// cbtacts.pas:CombatMoveCreature (425-472): each queued step in turn. A quick-fighting creature whose new cell is out of the view first scrolls
    /// the view to the cell it leaves (delta 2); the view then follows the creature (delta 1, or 3 for a quick fighter) and the creature is drawn on
    /// its new cell. The creature is drawn where the step puts it.
    /// </summary>
    public void AdvanceSteps(IndexedCanvas canvas, ICombatScene<TCreature> fight, double milliseconds)
    {
        if (stepping is not null)
        {
            stepClock += milliseconds;
            if (stepClock < StepMilliseconds)
            {
                return;
            }
            stepping = null;
        }
        if (!steps.TryDequeue(out var step))
        {
            moverAt = null;
            Draw(canvas, fight);
            return;
        }
        var map = fight.Map;
        if (!step.Shown)
        {
            // Out of sight: the step is heard and takes its time, and the view is left where it is.
            stepping = step;
            stepClock = 0;
            moverAt = null;
            Sound?.Invoke(StepSound);
            return;
        }
        if (step.Quick && !InView(map, step.ToX, step.ToY))
        {
            map.ScrollViewTo(step.FromX, step.FromY, 2);
        }
        map.ScrollViewTo(step.ToX, step.ToY, (byte)(step.Quick ? 3 : 1));
        stepping = step;
        stepClock = 0;
        Sound?.Invoke(StepSound);
        moverAt = (step.Creature, step.ToX, step.ToY);
        Draw(canvas, fight);
    }

    private (TCreature Creature, int X, int Y)? moverAt;

    // Where a creature the screen has not yet walked to its cell stands, or null when it stands where the fight has it.
    private (int X, int Y)? HeldAt(TCreature creature)
    {
        if (moverAt is { } mover && ReferenceEquals(mover.Creature, creature))
        {
            return (mover.X, mover.Y);
        }
        var next = steps.FirstOrDefault(step => ReferenceEquals(step.Creature, creature));
        return next is null ? null : (next.FromX, next.FromY);
    }

    private (int X, int Y) At(TCreature creature) => HeldAt(creature) ?? (creature.X, creature.Y);

    /// <summary>The terrain of every view cell, then each creature's icon that shows in it.</summary>
    public void Draw(IndexedCanvas canvas, ICombatScene<TCreature> fight)
    {
        var map = fight.Map;
        for (var row = 0; row < Cells; row++)
        {
            for (var column = 0; column < Cells; column++)
            {
                DrawTerrainCell(canvas, fight, column, row, map.ViewOriginX + column, map.ViewOriginY + row);
            }
        }
        map.CalcGridDeltas();
        for (var slot = 0; slot < fight.Creatures.Count; slot++)
        {
            var creature = fight.Creatures[slot];
            // A creature still walking is drawn on the cell it has been shown to reach, not where the turn left it.
            if (HeldAt(creature) is { } held)
            {
                if ((creature.Character.InPlay && creature.IconSize > 0) || Dying.Contains(creature))
                {
                    DrawIcon(canvas, creature, held.X - map.ViewOriginX, held.Y - map.ViewOriginY);
                }
            }
            else if (creature.Character.InPlay && creature.IconSize > 0 && map.CombatIconVisible(creature, false))
            {
                DrawIcon(canvas, creature, map.GridX[slot], map.GridY[slot]);
            }
            else if (Dying.Contains(creature)
                && creature.X - map.ViewOriginX is >= 0 and < Cells && creature.Y - map.ViewOriginY is >= 0 and < Cells)
            {
                DrawIcon(canvas, creature, creature.X - map.ViewOriginX, creature.Y - map.ViewOriginY);
            }
        }
    }

    /// <summary>
    /// cbtmap.pas:DrawCursorCell (226-250) at an arena cell: the view recentres on it when it is more than 3 cells from the middle, and the
    /// cell is marked.
    /// </summary>
    // User decision 2026-12-23: the cursor is drawn as the source does, the icon of animation slot 28 (COMSPR entry 15, cbtmap.pas:242)
    // over each cell of the cursor, then the creature on the cell over it (cbtmap.pas:245-249). The cursor is the size of the creature it
    // is put on (DisplayMapViewCentered, cbtmap.pas:637), and one cell for the manual aim (cbtacts.pas:1542, 1810). A missing COMSPR
    // entry leaves the cells without the cursor.
    public void DrawCursor(IndexedCanvas canvas, ICombatScene<TCreature> fight, int x, int y, byte delta = 3, byte size = 1)
    {
        fight.Map.ScrollViewTo(x, y, delta);
        Draw(canvas, fight);
        var column = x - fight.Map.ViewOriginX;
        var row = y - fight.Map.ViewOriginY;
        var cursor = FlashPose(new MissileFrame(CursorSlot, 0, false));
        for (var index = 0; index < 4; index++)
        {
            var (hasTile, dx, dy) = CombatMap<TCreature>.GetIconTileDelta(size, index);
            if (hasTile && cursor is not null && CombatScroll.ViewCoordsValid(column + dx, row + dy))
            {
                DrawClipped(canvas, cursor.Pixels, cursor.Width, cursor.Height, Left + (column + dx) * TilePixels, Top + (row + dy) * TilePixels);
            }
        }
        if (!CombatScroll.ViewCoordsValid(column, row))
        {
            return;
        }
        for (var slot = 0; slot < fight.Creatures.Count; slot++)
        {
            var creature = fight.Creatures[slot];
            if (creature.X != x || creature.Y != y)
            {
                continue;
            }
            if (creature.Character.InPlay && creature.IconSize > 0 && fight.Map.CombatIconVisible(creature, false))
            {
                DrawIcon(canvas, creature, fight.Map.GridX[slot], fight.Map.GridY[slot]);
            }
            else if (Dying.Contains(creature))
            {
                // The turn is worked out before it is shown, so the creature whose turn begins may already be down: it stays on the cursor
                // until its fall is shown, as in the source, which draws the cursor while it still stands (combat.pas:254).
                DrawIcon(canvas, creature, column, row);
            }
        }
    }

    /// <summary>The animation slot of the cursor icon (cbtmap.pas:242: iconAnimations[28]; COMSPR entry 28 - 13).</summary>
    public const byte CursorSlot = 28;

    // cbtmap.pas:DrawTerrainCell. DKK draws a cloud or a fallen body as the terrain beneath it with its picture over that; CoK
    // (cbtmap.pas:202) and Pool of Radiance (OVL31.PAS:490-498) draw the cell's own tile. A body waits for its fall to be shown.
    // DECIDED (user, 2026-12-30): CoK's and Pool of Radiance's body tile (cbtmap.pas:202; OVL31.PAS:490-498) has a plain floor
    // behind the body, which in the source squares off the walls and growth of its cell. The port draws the covered ground and
    // then the body tile with that floor color, the color of its first pixel, left clear.
    private void DrawTerrainCell(IndexedCanvas canvas, ICombatScene<TCreature> fight, int viewColumn, int viewRow, int arenaColumn, int arenaRow)
    {
        if (arenaColumn is < 0 or >= CombatArenaGrid.Width || arenaRow is < 0 or >= CombatArenaGrid.Height)
        {
            return;
        }
        var raw = fight.Arena.TerrainId(arenaColumn, arenaRow);
        var falling = raw == fight.Arena.Policy.SpecialTerrains.Corpse &&
            Dying.Any(creature => creature.X == arenaColumn && creature.Y == arenaRow);
        var wholeTileBody = raw == fight.Arena.Policy.SpecialTerrains.Corpse && !HasOverlay(raw) && !falling;
        var terrain = HasOverlay(raw) || falling || wholeTileBody ? fight.Map.ResolveTerrain(arenaColumn, arenaRow) : raw;
        if (!HasTerrain(terrain, fight.Arena.Policy))
        {
            terrain = OutsideTerrain;
        }
        var code = fight.Arena.Policy.GetTerrain(terrain).TileId;
        if (code == NoTile || code >= tiles.Count)
        {
            return;
        }
        canvas.Draw(tiles[code], TilePixels, TilePixels, Left + viewColumn * TilePixels, Top + viewRow * TilePixels);
        if (wholeTileBody && fight.Arena.Policy.GetTerrain(raw).TileId is var bodyCode && bodyCode < tiles.Count)
        {
            var body = tiles[bodyCode];
            canvas.Draw(body, TilePixels, TilePixels, Left + viewColumn * TilePixels, Top + viewRow * TilePixels, body[0]);
        }
        // cbtmap.pas:193-216: under a cloud or a body the beneath terrain is drawn first, then the cloud's or the body's own picture over it.
        if (HasOverlay(raw) && !falling && Overlay(fight.Arena.Policy.GetTerrain(raw).TileId) is { } overlay)
        {
            canvas.Draw(overlay.Pixels, overlay.Width, overlay.Height, Left + viewColumn * TilePixels, Top + viewRow * TilePixels, IconImage.Transparent);
        }
    }

    private IconImage? Overlay(byte code)
    {
        if (!overlays.TryGetValue(code, out var overlay))
        {
            try
            {
                overlay = art.LoadCombatOverlay(code);
            }
            catch (Exception exception) when (exception is InvalidDataException or KeyNotFoundException or EndOfStreamException or IOException)
            {
                // A missing or damaged picture is left out; the terrain beneath still shows.
                overlay = null;
            }
            overlays[code] = overlay;
        }
        return overlay;
    }

    // MapTiles.DrawIconAnimSprite (95-108): the icon, mirrored for the facings past southeast, clipped to the view.
    private void DrawIcon(IndexedCanvas canvas, TCreature creature, int viewColumn, int viewRow)
    {
        if (!icons.TryGetValue(creature, out var poses) || poses.Length == 0)
        {
            return;
        }
        var pose = poses.Length > 1 && Posed.Contains(creature) ? poses[1] : poses[0];
        var pixels = (int)creature.Facing > 3 ? Mirror(pose) : pose.Pixels;
        DrawClipped(canvas, pixels, pose.Width, pose.Height, Left + viewColumn * TilePixels, Top + viewRow * TilePixels);
    }

    private static byte[] Mirror(IconImage icon)
    {
        var mirrored = new byte[icon.Pixels.Length];
        for (var y = 0; y < icon.Height; y++)
        {
            for (var x = 0; x < icon.Width; x++)
            {
                mirrored[y * icon.Width + x] = icon.Pixels[y * icon.Width + icon.Width - 1 - x];
            }
        }
        return mirrored;
    }

    private static void DrawClipped(IndexedCanvas canvas, byte[] pixels, int width, int height, int x, int y)
    {
        var x0 = Math.Max(x, Left);
        var y0 = Math.Max(y, Top);
        var x1 = Math.Min(x + width, Left + ViewPixels);
        var y1 = Math.Min(y + height, Top + ViewPixels);
        if (x1 <= x0 || y1 <= y0)
        {
            return;
        }
        var cropped = new byte[(x1 - x0) * (y1 - y0)];
        for (var row = y0; row < y1; row++)
        {
            Array.Copy(pixels, (row - y) * width + (x0 - x), cropped, (row - y0) * (x1 - x0), x1 - x0);
        }
        canvas.Draw(cropped, x1 - x0, y1 - y0, x0, y0, IconImage.Transparent);
    }
}
