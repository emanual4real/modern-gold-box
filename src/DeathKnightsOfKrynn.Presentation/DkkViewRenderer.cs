using DeathKnightsOfKrynn.Formats.Maps;
using ModernGoldBox.Formats;
using ModernGoldBox.Presentation;

namespace DeathKnightsOfKrynn.Presentation;

/// <summary>
/// Draws the exploration screen: the view frame (border.pas:DrawViewFrame,
/// lines 63-80) and the 3D view (view3d.pas:Display3DMapView and DrawBackdrop).
/// </summary>
public sealed class DkkViewRenderer
{
    public const int ScreenWidth = 320;
    public const int ScreenHeight = 200;

    // The view is composed at cell (2,2) and flushed one cell right and down
    // (blit.pas:FlushView, lines 756-835): the 88x88 view starts at cell 3,3.
    private const int ViewCell = DungeonViewRenderer.ViewCell;

    // view3d.pas:DrawAutoMap, lines 71-107.
    private static readonly AreaMapSymbols AreaMap = new(281, 297);
    private const byte DarkGray = 8;

    private readonly ExplorationViewportBuilder viewports = new();

    public void Draw(IndexedCanvas canvas, DkkGraphics graphics, DkkViewScene scene)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(graphics);
        ArgumentNullException.ThrowIfNull(scene);
        new DkkFrames(graphics).DrawViewFrame(canvas, scene.MoonPhases);
        DrawView(canvas, graphics, scene);
    }

    /// <summary>mapview.pas:DisplayMapView for the 3D view (view3d.pas:Display3DMapView, lines 275-494, with DrawBackdrop): the view alone, not the frame.</summary>
    public void DrawMapView(IndexedCanvas canvas, DkkGraphics graphics, DkkViewScene scene) => DrawView(canvas, graphics, scene);

    /// <summary>view3d.pas:Display3DMapView, lines 275-494, with DrawBackdrop.</summary>
    private void DrawView(IndexedCanvas canvas, DkkGraphics graphics, DkkViewScene scene)
    {
        if (scene.AutomapOn)
        {
            DungeonViewRenderer.DrawAreaMap(canvas, graphics, AreaMap,
                (x, y, side) => DkkAreaMap.WallType(scene, x, y, side), scene.X, scene.Y, scene.Facing,
                scene.Explored is { } explored ? (x, y) => explored.Contains(DkkAreaWalls.ExploredId(scene.MapId, scene.ScriptId), x, y) : null,
                (x, y, side) => DkkAreaMap.Side(scene, x, y, side), DkkAreaMap.ExitColor);
            return;
        }
        DrawBackdrop(canvas, graphics, scene);
        // view3d.pas:GetWallType, lines 209-218: no walls off the map in
        // scripts 0 and 80.
        var view = viewports.Build(
            scene.X,
            scene.Y,
            scene.Facing,
            (x, y, side) => scene.Map!.WallType(x, y, side),
            scene.ScriptId is 0 or 80);
        DungeonViewRenderer.DrawWalls(canvas, graphics, view);
    }

    /// <summary>view3d.pas:DrawBackdrop, lines 120-145.</summary>
    private static void DrawBackdrop(IndexedCanvas canvas, DkkGraphics graphics, DkkViewScene scene)
    {
        var x = ViewCell * DkkGraphics.SymbolSize;
        var y = ViewCell * DkkGraphics.SymbolSize;
        // mapview.pas:DisplayMapView, lines 61-65 and 74.
        var sky = DungeonViewTables.SkyColor(scene.Event > 0x7F ? scene.SkyA : scene.SkyB);
        canvas.Fill(x, y, DkkGraphics.PictureSize, 44, sky);
        // paletteFloor is never set outside CGA, so it stays 0.
        canvas.Fill(x, y + 44, DkkGraphics.PictureSize, 2, 0);
        canvas.Fill(x, y + 46, DkkGraphics.PictureSize, 42, DarkGray);
        // Both pictures are loaded without a mask (gameinit.pas:228-229,
        // view3d.pas:441, gdconsts.pas:pictureMode), so they draw opaque.
        if ((scene.Event & 0x80) != 0)
        {
            DrawPicture(canvas, graphics.Backdrop, x, y);
        }
        else
        {
            DrawPicture(canvas, graphics.SkyGround, x, y);
            if (graphics.SkyGround is not null && scene.Hour >= 14)
            {
                DrawPicture(canvas, graphics.EveningSky, x, y);
            }
        }
    }

    private static void DrawPicture(IndexedCanvas canvas, DaxPicture? picture, int x, int y)
    {
        if (picture is not null)
        {
            canvas.Draw(picture.Frames[0], picture.PixelWidth, picture.Height, x, y);
        }
    }
}
