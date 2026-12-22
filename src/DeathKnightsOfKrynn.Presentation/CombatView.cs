using DeathKnightsOfKrynn.Core.Combat;
using DeathKnightsOfKrynn.Formats.Scripting;
using ModernGoldBox.Presentation;

namespace DeathKnightsOfKrynn.Presentation;

/// <summary>
/// The arena of a fight (cbtmap.pas, DKK): the combat frame, and the 7 by 7 cells of the view, each a 24 by 24 tile, with the creatures' icons
/// on them (DrawTerrainCell 180-224, ScrollView 418-444, MapTiles.DrawIconAnimSprite).
/// </summary>
// Unimplemented: the clouds' and bodies' overlay icons on their cells (cbtmap.pas:206-218, iconAnimations[code + 13]; the terrain beneath is drawn),
// the cursor cell (DrawCursorCell), the panel on the right (CombatPrintCreatureInfo), the combat menu, and the second pose of an icon (the move
// and attack animations, E3).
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
            icons[fight.Creatures[slot]] = LoadIcon(fight.Creatures[slot], fight.State.Combatants[slot].IsPartyMember);
        }
        frames.DrawCombatFrame(canvas, moonPhases);
        fight.Map.ScrollViewTo(fight.Map.ViewOriginX + 3, fight.Map.ViewOriginY + 3, 255);
        Draw(canvas, fight);
    }

    /// <summary>cbtmap.pas:ScrollView (418-444) toward a creature: the view moves when it is more than 3 cells from the middle.</summary>
    public void ScrollTo(IndexedCanvas canvas, FightSession fight, RoundCreature creature)
    {
        fight.Map.ScrollViewTo(creature.X, creature.Y, 3);
        Draw(canvas, fight);
    }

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
            if (creature.Character.Enabled && creature.IconSize > 0 && map.CombatIconVisible(creature, false))
            {
                DrawIcon(canvas, creature, map.GridX[slot], map.GridY[slot]);
            }
        }
    }

    /// <summary>
    /// cbtmap.pas:DrawCursorCell (226-250) at an arena cell: the view recentres on it when it is more than 3 cells from the middle, and the
    /// cell is marked.
    /// </summary>
    // PORT DEFECT: the source draws the cursor icon (iconAnimations[28], cbtmap.pas:240); the port outlines the cell in white.
    public void DrawCursor(IndexedCanvas canvas, FightSession fight, int x, int y)
    {
        fight.Map.ScrollViewTo(x, y, 3);
        Draw(canvas, fight);
        var column = x - fight.Map.ViewOriginX;
        var row = y - fight.Map.ViewOriginY;
        if (column is < 0 or >= Cells || row is < 0 or >= Cells)
        {
            return;
        }
        var left = Left + column * TilePixels;
        var top = Top + row * TilePixels;
        canvas.Fill(left, top, TilePixels, 1, 15);
        canvas.Fill(left, top + TilePixels - 1, TilePixels, 1, 15);
        canvas.Fill(left, top, 1, TilePixels, 15);
        canvas.Fill(left + TilePixels - 1, top, 1, TilePixels, 15);
    }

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
        var code = CombatTerrainTable.Get(terrain).Code;
        if (code == NoTile || code >= tiles.Count)
        {
            return;
        }
        canvas.Draw(tiles[code], TilePixels, TilePixels, Left + viewColumn * TilePixels, Top + viewRow * TilePixels);
        // cbtmap.pas:193-216: under a cloud or a body the beneath terrain is drawn first, then the cloud's or the body's own picture over it.
        var raw = fight.State.Arena.TerrainId(arenaColumn, arenaRow);
        if (raw is >= 28 and <= 31 && Overlay(CombatTerrainTable.Get(raw).Code) is { } overlay)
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

    private IconImage[] LoadIcon(RoundCreature creature, bool partyMember)
    {
        try
        {
            var character = creature.Character;
            return partyMember
                ? graphics.LoadCharIcon(character.Appearance.IconHead, character.Appearance.IconBody, character.Appearance.IconSize, character.Appearance.IconColors)
                : graphics.LoadMonsterIcon(character.Identity.CreatureId);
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
