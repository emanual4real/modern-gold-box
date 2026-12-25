using DeathKnightsOfKrynn.Core.Audio;
using DeathKnightsOfKrynn.Core.Combat;
using DeathKnightsOfKrynn.Formats.Scripting;
using ModernGoldBox.Presentation;

namespace DeathKnightsOfKrynn.Presentation;

/// <summary>
/// The arena of a fight (cbtmap.pas, DKK): the combat frame, and the 7 by 7 cells of the view, each a 24 by 24 tile, with the creatures' icons
/// on them (DrawTerrainCell 180-224, ScrollView 418-444, MapTiles.DrawIconAnimSprite).
/// </summary>
// PORT DEFECT: cbtacts.pas:914-918 fly the missile before the attack is rolled; the flight is shown once the turn's step is done.
public sealed class CombatView(DkkGraphics graphics, DkkFrames frames)
{
    /// <summary>The view's upper-left corner in pixels: the combat frame's one-cell border.</summary>
    public const int Left = 8;
    public const int Top = 8;
    public const int Cells = 7;
    public const int TilePixels = 24;
    public const int ViewPixels = Cells * TilePixels;

    // gdconsts.pas:terrain codes 255 draw nothing; C_Terr: the overlay terrains.
    private const byte NoTile = 255;
    private const byte OutsideTerrain = 21;

    private readonly Dictionary<RoundCreature, IconImage[]> icons = [];
    private readonly Dictionary<byte, IconImage?> overlays = [];

    /// <summary>The creatures drawn in their second pose (maptiles.pas:DrawIconAnimSprite, frame 1): the attackers and casters of the moment.</summary>
    public IReadOnlyCollection<RoundCreature> Posed { get; set; } = [];

    /// <summary>
    /// Creatures that went down in the turn just worked out and whose falling picture has not been shown yet. cbtmap.pas:CreatureDowned (552-587) leaves the
    /// icon on its cell, and the corpse off it, until the fall has been drawn; the port works a turn out first, so these are drawn as they stood.
    /// </summary>
    public HashSet<RoundCreature> Dying { get; } = [];
    private IReadOnlyList<byte[]> tiles = [];

    /// <summary>
    /// charhlp.pas:DisplayCombatInterface (1576-1581) after combatst.pas:LoadCombatTileSet: the frame, the tiles, the icons, and the view
    /// recentred on its middle (ScrollView(ox + 3, oy + 3, 255)).
    /// </summary>
    public void Open(IndexedCanvas canvas, FightSession fight, bool dungeon, IReadOnlyList<int> moonPhases)
    {
        tiles = graphics.LoadCombatTiles(dungeon);
        icons.Clear();
        overlays.Clear();
        for (var slot = 0; slot < fight.Creatures.Count; slot++)
        {
            icons[fight.Creatures[slot]] = LoadIcon(fight.Creatures[slot], fight.State.Combatants[slot].IsPartyMember, fight.MonsterIcons);
        }
        frames.DrawCombatFrame(canvas, moonPhases);
        fight.Map.ScrollViewTo(fight.Map.ViewOriginX + 3, fight.Map.ViewOriginY + 3, 255);
        Draw(canvas, fight);
    }

    /// <summary>Music.SendSoundCommand: told each sound as its picture shows (a missile, a burst, a step); none when null.</summary>
    public Action<ushort>? Sound { get; set; }

    private MissileFlight? flight;
    private int flightStep;
    private double flightClock;
    private readonly Dictionary<(byte, byte), IconImage?> poses = [];

    /// <summary>True while a missile is in flight (<see cref="BeginFlight"/> to the last <see cref="AdvanceFlight"/>).</summary>
    public bool Flying => flight is not null;

    /// <summary>
    /// charhlp.pas:CombatAnimateMovingIcon (1081-1252): starts a missile on its way. The view is centred between the ends when one is out of it
    /// and they are within 6 cells of each other (1143-1155).
    /// </summary>
    public void BeginFlight(IndexedCanvas canvas, FightSession fight, MissileFlight missile)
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
        var first = missile.Positions[0];
        var last = missile.Positions[^1];
        var map = fight.Map;
        var (startX, startY) = (first.X / MissileFlight.Thirds, first.Y / MissileFlight.Thirds);
        var (endX, endY) = (last.X / MissileFlight.Thirds, last.Y / MissileFlight.Thirds);
        if (!InView(map, startX, startY) || !InView(map, endX, endY))
        {
            if (Math.Abs(endX - startX) <= 6 && Math.Abs(endY - startY) <= 6)
            {
                map.ScrollViewTo(startX + (endX - startX) / 2, startY + (endY - startY) / 2, 255);
            }
        }
        Draw(canvas, fight);
    }

    /// <summary>
    /// Plays the flight on: the icon is drawn at each step and held for the weapon's pace. Returns true while the flight goes on; after its
    /// last step the view is redrawn without the icon (and recentred on the defender when that cell was out of it, 1239-1241).
    /// </summary>
    public bool AdvanceFlight(IndexedCanvas canvas, FightSession fight, double milliseconds)
    {
        if (flight is not { } missile)
        {
            return false;
        }
        flightClock += milliseconds;
        if (bursting)
        {
            return AdvanceBurst(canvas, fight, missile);
        }
        var moved = false;
        while (flightStep < missile.Positions.Count && (flightStep == 0 || flightClock >= missile.Pace))
        {
            if (flightStep > 0)
            {
                flightClock -= missile.Pace;
            }
            flightStep++;
            moved = true;
        }
        if (!moved && flightStep >= missile.Positions.Count && flightClock >= missile.Pace)
        {
            var last = missile.Positions[^1];
            if (missile.Burst is { } burstAtEnd)
            {
                StartBurst(canvas, fight, burstAtEnd);
                return true;
            }
            flight = null;
            fight.Map.ScrollViewTo(last.X / MissileFlight.Thirds, last.Y / MissileFlight.Thirds, 3);
            Draw(canvas, fight);
            return false;
        }
        if (moved)
        {
            DrawFlight(canvas, fight, missile, flightStep - 1);
        }
        return true;
    }

    /// <summary>
    /// charhlp.pas:PrintNameStringAnim (1266-1305): one frame of the flash drawn over a creature, animation slot <paramref name="cell"/> (22 for
    /// an effect, 24 for damage) turned through its four facings. The view is scrolled to the creature first when it is out of it.
    /// </summary>
    public void DrawFlash(IndexedCanvas canvas, FightSession fight, RoundCreature creature, byte cell, int frame)
    {
        var map = fight.Map;
        if (!map.CombatIconVisible(creature, true))
        {
            map.ScrollViewTo(creature.X, creature.Y, 3);
        }
        Draw(canvas, fight);
        var picture = MissileFlight.Spinning(cell)[frame % 4];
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
            Left + (creature.X - map.ViewOriginX) * TilePixels,
            Top + (creature.Y - map.ViewOriginY) * TilePixels);
    }

    /// <summary>
    /// cbtmap.pas:CreatureDowned (551-561): frame 0 to 8 of the falling picture (animation slot 23, its two poses in turn) over the cell the
    /// creature stood on.
    /// </summary>
    public void DrawDown(IndexedCanvas canvas, FightSession fight, RoundCreature creature, int frame, byte size)
    {
        var map = fight.Map;
        if (!map.CombatIconVisible(creature, true))
        {
            map.ScrollViewTo(creature.X, creature.Y, 3);
        }
        Draw(canvas, fight);
        if (FlashPose(new MissileFrame(23, (byte)(frame % 2), false)) is { } pose)
        {
            // cbtmap.pas:562-569: the picture is blitted on every tile of the icon's footprint (GetIconTileDelta), so a two-cell creature
            // shows it on both cells. A size of 0 (no footprint) falls back to the creature's own cell.
            var tiles = 0;
            for (var tile = 0; tile < 4; tile++)
            {
                var (has, dx, dy) = CombatMap.GetIconTileDelta(size, tile);
                if (!has)
                {
                    continue;
                }
                tiles++;
                DrawClipped(canvas, pose.Pixels, pose.Width, pose.Height, Left + (creature.X + dx - map.ViewOriginX) * TilePixels, Top + (creature.Y + dy - map.ViewOriginY) * TilePixels);
            }
            if (tiles == 0)
            {
                DrawClipped(canvas, pose.Pixels, pose.Width, pose.Height, Left + (creature.X - map.ViewOriginX) * TilePixels, Top + (creature.Y - map.ViewOriginY) * TilePixels);
            }
        }
    }

    private IconImage? FlashPose(MissileFrame frame)
    {
        if (!poses.TryGetValue((frame.Cell, frame.Half), out var pose))
        {
            try
            {
                pose = graphics.LoadCombatPose(frame.Cell, frame.Half);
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
    private void StartBurst(IndexedCanvas canvas, FightSession fight, ScatterBurst burst)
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
    private bool AdvanceBurst(IndexedCanvas canvas, FightSession fight, MissileFlight missile)
    {
        var burst = missile.Burst!;
        var rings = burst.Radius * MissileFlight.Thirds + 1;
        while (flightClock >= RingMilliseconds)
        {
            flightClock -= RingMilliseconds;
            if (ring >= rings)
            {
                flight = null;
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
                    Left + (drawX + 9) * (TilePixels / MissileFlight.Thirds),
                    Top + (drawY + 9) * (TilePixels / MissileFlight.Thirds));
            }
        }
        return true;
    }

    private static bool InView(CombatMap map, int x, int y) =>
        x - map.ViewOriginX is >= 0 and < Cells && y - map.ViewOriginY is >= 0 and < Cells;

    private void DrawFlight(IndexedCanvas canvas, FightSession fight, MissileFlight missile, int step)
    {
        Draw(canvas, fight);
        var frame = missile.Frames[step % missile.Frames.Count];
        if (!poses.TryGetValue((frame.Cell, frame.Half), out var pose))
        {
            try
            {
                pose = graphics.LoadCombatPose(frame.Cell, frame.Half);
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
        var position = missile.Positions[step];
        var pixelX = Left + (position.X - fight.Map.ViewOriginX * MissileFlight.Thirds) * (TilePixels / MissileFlight.Thirds);
        var pixelY = Top + (position.Y - fight.Map.ViewOriginY * MissileFlight.Thirds) * (TilePixels / MissileFlight.Thirds);
        DrawClipped(canvas, frame.Mirror ? Mirror(pose) : pose.Pixels, pose.Width, pose.Height, pixelX, pixelY);
    }

    /// <summary>cbtmap.pas:ScrollView (418-444) toward a creature: the view moves when it is more than <paramref name="delta"/> cells from the middle.</summary>
    public void ScrollTo(IndexedCanvas canvas, FightSession fight, RoundCreature creature, byte delta = 3)
    {
        fight.Map.ScrollViewTo(creature.X, creature.Y, delta);
        Draw(canvas, fight);
    }

    private readonly Queue<MoveStep> steps = new();
    private MoveStep? stepping;
    private double stepClock;

    /// <summary>The pause between the steps of a creature shown crossing the arena.</summary>
    // PORT DEFECT: cbtacts.pas:CombatMoveCreature (425-472) draws a step and goes on at once, the step sound and the drawing being its time;
    // the sound is played in the background here, so each step is held a moment.
    public const double StepMilliseconds = 120;

    /// <summary>True while steps wait to be shown.</summary>
    public bool Stepping => stepping is not null || steps.Count > 0;

    /// <summary>Queues the steps a creature made (cbtacts.pas:CombatMoveCreature) to be shown one at a time.</summary>
    public void QueueSteps(IEnumerable<MoveStep> moves)
    {
        foreach (var move in moves)
        {
            steps.Enqueue(move);
        }
    }

    /// <summary>
    /// cbtacts.pas:CombatMoveCreature (425-472): each queued step in turn. A quick-fighting creature whose new cell is out of the view first scrolls
    /// the view to the cell it leaves (delta 2); the view then follows the creature (delta 1, or 3 for a quick fighter) and the creature is drawn on
    /// its new cell. The creature is drawn where the step puts it; the fight itself has finished the turn.
    /// </summary>
    public void AdvanceSteps(IndexedCanvas canvas, FightSession fight, double milliseconds)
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
        if (step.Quick && !InView(map, step.ToX, step.ToY))
        {
            map.ScrollViewTo(step.FromX, step.FromY, 2);
        }
        map.ScrollViewTo(step.ToX, step.ToY, (byte)(step.Quick ? 3 : 1));
        stepping = step;
        stepClock = 0;
        Sound?.Invoke(SoundCommands.Step);
        moverAt = (step.Creature, step.ToX, step.ToY);
        Draw(canvas, fight);
    }

    private (RoundCreature Creature, int X, int Y)? moverAt;

    /// <summary>The terrain of every view cell, then each creature's icon that shows in it.</summary>
    public void Draw(IndexedCanvas canvas, FightSession fight)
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
            // A creature shown mid-walk is drawn on the cell of its step, not where the turn left it.
            if (moverAt is { } mover && ReferenceEquals(mover.Creature, creature))
            {
                if (creature.Character.Enabled && creature.IconSize > 0)
                {
                    DrawIcon(canvas, creature, mover.X - map.ViewOriginX, mover.Y - map.ViewOriginY);
                }
            }
            else if (creature.Character.Enabled && creature.IconSize > 0 && map.CombatIconVisible(creature, false))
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
    // over the cell, then the creature on the cell over it (cbtmap.pas:245-249). The cursor is one cell (cursorSize 1, cbtacts.pas:1542,
    // 1810). A missing COMSPR entry leaves the cell without the cursor.
    // PORT DEFECT: cbtmap.pas:239-243 also draws the cursor over each cell of a larger cursorSize (cbtmap.pas:637, the cursor of a big
    // creature); the port's cursor is always one cell.
    public void DrawCursor(IndexedCanvas canvas, FightSession fight, int x, int y, byte delta = 3)
    {
        fight.Map.ScrollViewTo(x, y, delta);
        Draw(canvas, fight);
        var column = x - fight.Map.ViewOriginX;
        var row = y - fight.Map.ViewOriginY;
        if (column is < 0 or >= Cells || row is < 0 or >= Cells)
        {
            return;
        }
        if (FlashPose(new MissileFrame(CursorSlot, 0, false)) is { } cursor)
        {
            DrawClipped(canvas, cursor.Pixels, cursor.Width, cursor.Height, Left + column * TilePixels, Top + row * TilePixels);
        }
        for (var slot = 0; slot < fight.Creatures.Count; slot++)
        {
            var creature = fight.Creatures[slot];
            if (creature.X == x && creature.Y == y && creature.Character.Enabled && creature.IconSize > 0
                && fight.Map.CombatIconVisible(creature, false))
            {
                DrawIcon(canvas, creature, fight.Map.GridX[slot], fight.Map.GridY[slot]);
            }
        }
    }

    /// <summary>The animation slot of the cursor icon (cbtmap.pas:242: iconAnimations[28]; COMSPR entry 28 - 13).</summary>
    public const byte CursorSlot = 28;

    // cbtmap.pas:DrawTerrainCell: a cloud or a fallen body is drawn as the terrain beneath it.
    private void DrawTerrainCell(IndexedCanvas canvas, FightSession fight, int viewColumn, int viewRow, int arenaColumn, int arenaRow)
    {
        if (arenaColumn is < 0 or >= CombatArena.Width || arenaRow is < 0 or >= CombatArena.Height)
        {
            return;
        }
        var terrain = fight.Map.ResolveTerrain(arenaColumn, arenaRow);
        if (terrain is > 69 or 0)
        {
            terrain = OutsideTerrain;
        }
        var code = CombatTerrainTable.Get(terrain).TileId;
        if (code == NoTile || code >= tiles.Count)
        {
            return;
        }
        canvas.Draw(tiles[code], TilePixels, TilePixels, Left + viewColumn * TilePixels, Top + viewRow * TilePixels);
        // cbtmap.pas:193-216: under a cloud or a body the beneath terrain is drawn first, then the cloud's or the body's own picture over it.
        var raw = fight.State.Arena.TerrainId(arenaColumn, arenaRow);
        if (raw is >= 28 and <= 31 && !(raw == 31 && Dying.Any(creature => creature.X == arenaColumn && creature.Y == arenaRow))
            && Overlay(CombatTerrainTable.Get(raw).TileId) is { } overlay)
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
                overlay = graphics.LoadCombatOverlay(code);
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
    private void DrawIcon(IndexedCanvas canvas, RoundCreature creature, int viewColumn, int viewRow)
    {
        if (!icons.TryGetValue(creature, out var poses) || poses.Length == 0)
        {
            return;
        }
        var pose = poses.Length > 1 && Posed.Contains(creature) ? poses[1] : poses[0];
        var pixels = (int)creature.Facing > 3 ? Mirror(pose) : pose.Pixels;
        DrawClipped(canvas, pixels, pose.Width, pose.Height, Left + viewColumn * TilePixels, Top + viewRow * TilePixels);
    }

    private IconImage[] LoadIcon(RoundCreature creature, bool partyMember, IReadOnlyDictionary<int, byte> monsterIcons)
    {
        try
        {
            var character = creature.Character;
            // saveload.pas:811-816: a party member whose NPC value is a non-player (bit 7) has the CPIC icon of its creature, not a
            // character's head and body.
            return partyMember && character.Identity.Npc < 0x80
                ? graphics.LoadCharIcon(character.Appearance.IconHead, character.Appearance.IconBody, character.Appearance.IconSize, character.Appearance.IconColors)
                : graphics.LoadMonsterIcon(monsterIcons.TryGetValue(character.Appearance.PartyOrder, out var picture) && !partyMember
                    ? picture
                    : character.Identity.CreatureId);
        }
        catch (Exception exception) when (exception is InvalidDataException or KeyNotFoundException or EndOfStreamException or IOException)
        {
            // A missing or damaged icon is left out; the creature is still in the fight.
            return [];
        }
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
