using ModernGoldBox.Core;
using ModernGoldBox.Formats;
using ModernGoldBox.Presentation;
using ModernGoldBox.Presentation.Menus;
using PoolOfRadiance.Core.Exploration;

namespace PoolOfRadiance.Presentation;

/// <summary>A line of the party list.</summary>
public sealed record RosterLine(string Name, int ArmorClass, int HitPoints);

/// <summary>
/// The 3D area screen: the windows (RES12.PAS:DrawViewWindows), the view (OVL26.PAS:ShowAreaView), the party list,
/// the location line and the command menu (OVL14.PAS:HandleWildernessKeys).
/// </summary>
public sealed class ExplorationScreen
{
    private const string Commands = "Area Cast View Encamp Search Look";
    private const byte White = 15, LightGreen = 10, LightCyan = 11, LightGray = 7, Brown = 6;
    private const int ViewPixels = 24, ViewSize = 88;
    private const double MessageMilliseconds = 1000;

    // ECL3 block 0 stores these for New Phlan (script addresses $991A-$9934): the wall view ids of a cell outside
    // (11, or 8 from hour 14) and inside (10), which POOLVARS.PAS:1077, WallViewIdTable, turns into the colors.
    // Unimplemented: the script itself and every other area (phase 3).
    private const byte DaySky = 11, NightSky = 0, InteriorCeiling = 12;

    // OVL29.PAS:DrawWallMap: the party arrow is $100, the wall combinations from $104.
    private static readonly AreaMapSymbols AreaMap = new(260, 256);

    private readonly PoolOfRadianceGraphics graphics;
    private readonly CanvasText text;
    private readonly HorizontalMenuView menu;
    private readonly GeoMap map;
    private readonly IReadOnlyList<RosterLine> roster;
    private readonly ExplorationViewportBuilder viewports = new();
    private double messageLeft;

    public ExplorationScreen(PoolOfRadianceGraphics graphics, CanvasText text, GeoMap map, IReadOnlyList<RosterLine> roster)
    {
        this.graphics = graphics;
        this.text = text;
        this.map = map;
        this.roster = roster;
        menu = new(text, new HorizontalMenu());
        Party = new((column, row, facing) => map.BarrierType(column, row, (MapFacing)facing));
    }

    public PartyExploration Party { get; }

    public bool AreaMapShown { get; private set; }

    /// <summary>The message on the menu line, or null while the menu is there.</summary>
    public string? Message { get; private set; }

    public void Draw(IndexedCanvas canvas)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        canvas.Clear();
        DrawWindow(canvas, 1, 1, 38, 22);
        DrawWindow(canvas, 1, 17, 38, 22);
        DrawWindow(canvas, 1, 1, 15, 15);
        DrawWindow(canvas, 3, 3, 13, 13);
        DrawView(canvas);
        DrawRoster(canvas);
        DrawLocation(canvas);
        OpenMenu(canvas);
    }

    /// <summary>
    /// A key: an arrow (<paramref name="extended"/>, with the DOS scan code 72 up, 80 down, 75 left, 77 right) moves,
    /// anything else goes to the command menu.
    /// </summary>
    public void PressKey(IndexedCanvas canvas, char key, bool extended)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        Message = null;
        string? message = null;
        if (extended)
        {
            switch ((int)key)
            {
                case 72:
                    message = Party.Forward() == StepResult.Locked ? "Locked." : null;
                    break;
                case 80:
                    Party.TurnAround();
                    break;
                case 75:
                    Party.TurnLeft();
                    break;
                case 77:
                    Party.TurnRight();
                    break;
            }
        }
        else if (menu.PressKey(canvas, key, false) is { } answer && !menu.Menu.ExtendedKey)
        {
            switch (answer)
            {
                case 0:
                    AreaMapShown = !AreaMapShown;
                    break;
                case 4:
                    Party.ToggleSearch();
                    break;
                case 5:
                    Party.Look();
                    break;
                default:
                    // Unimplemented: Cast, View and Encamp (phase 2).
                    message = "Not ported yet.";
                    break;
            }
        }
        else if (menu.IsOpen)
        {
            return;
        }

        Draw(canvas);
        if (message is not null)
        {
            Message = message;
            messageLeft = MessageMilliseconds;
            CanvasText.ClearRect(canvas, 0, 24, 39, 24);
            text.DisplayString(canvas, 0, 24, LightGreen, 0, message);
        }
    }

    /// <summary>Time passes: a message gives the line back to the menu.</summary>
    public void Advance(IndexedCanvas canvas, double elapsedMilliseconds)
    {
        if (Message is null || (messageLeft -= elapsedMilliseconds) > 0)
        {
            return;
        }
        Message = null;
        Draw(canvas);
    }

    private void OpenMenu(IndexedCanvas canvas)
    {
        CanvasText.ClearRect(canvas, 0, 24, 39, 24);
        // Six words, ordinals 0 to 5.
        menu.Menu.EnableChoices(5);
        menu.Open(canvas, "", Commands);
    }

    // RES09.PAS:DrawWindow: the inside is cleared and the frame drawn one cell outside it, from symbol $114.
    private void DrawWindow(IndexedCanvas canvas, int left, int top, int right, int bottom)
    {
        CanvasText.ClearRect(canvas, left, top, right, bottom);
        const int Corner = 276, Vertical = 277, Horizontal = 278;
        for (var column = left; column <= right; column++)
        {
            Put(canvas, column, top - 1, Horizontal);
            Put(canvas, column, bottom + 1, Horizontal);
        }
        for (var row = top; row <= bottom; row++)
        {
            Put(canvas, left - 1, row, Vertical);
            Put(canvas, right + 1, row, Vertical);
        }
        foreach (var column in new[] { left - 1, right + 1 })
        {
            Put(canvas, column, top - 1, Corner);
            Put(canvas, column, bottom + 1, Corner);
        }
    }

    private void Put(IndexedCanvas canvas, int column, int row, int symbol)
    {
        if (graphics.Symbol(symbol) is { } pixels)
        {
            canvas.Draw(pixels, 8, 8, column * 8, row * 8);
        }
    }

    private void DrawView(IndexedCanvas canvas)
    {
        byte WallType(int x, int y, MapFacing side) => map.WallType(x, y, side);
        if (AreaMapShown)
        {
            DungeonViewRenderer.DrawAreaMap(canvas, graphics, AreaMap, WallType, Party.Column, Party.Row,
                (MapFacing)Party.Facing);
            return;
        }
        // OVL29.PAS:DrawWallDescriptors: the ceiling or sky, a black line, two gray lines and the floor.
        var interior = map.EventAt(Party.Column, Party.Row) > 0x7F;
        var sky = interior ? InteriorCeiling : Party.Clock[GameClockUnit.Hour] >= 14 ? NightSky : DaySky;
        canvas.Fill(ViewPixels, ViewPixels, ViewSize, 43, sky);
        canvas.Fill(ViewPixels, ViewPixels + 43, ViewSize, 1, 0);
        canvas.Fill(ViewPixels, ViewPixels + 44, ViewSize, 2, LightGray);
        canvas.Fill(ViewPixels, ViewPixels + 46, ViewSize, 42, Brown);
        // OVL29.PAS:WallIdAt: New Phlan is script block 0, which has no walls off the map.
        DungeonViewRenderer.DrawWalls(canvas, graphics,
            viewports.Build(Party.Column, Party.Row, (MapFacing)Party.Facing, WallType, outsideIsEmpty: true));
    }

    // RES12.PAS:DrawPartyRoster.
    // Unimplemented: choosing the selected character, and the colors for one who is down or charmed (phase 2).
    private void DrawRoster(IndexedCanvas canvas)
    {
        text.DisplayString(canvas, 17, 2, White, 0, "Name");
        text.DisplayString(canvas, 33, 2, White, 0, "AC  HP");
        for (var index = 0; index < roster.Count; index++)
        {
            var line = roster[index];
            var row = 4 + index;
            text.DisplayString(canvas, 17, row, index == 0 ? White : LightCyan, 0, line.Name);
            text.DisplayString(canvas, 32, row, LightGreen, 0, $"{line.ArmorClass,3}");
            text.DisplayString(canvas, 36, row, LightGreen, 0, $"{line.HitPoints,3}");
        }
    }

    // RES12.PAS:DrawLocationLine.
    private void DrawLocation(IndexedCanvas canvas)
    {
        var clock = Party.Clock;
        var facing = new[] { "N", "E", "S", "W" }[Party.Facing / 2];
        var line = $"{Party.Column},{Party.Row} {facing} {clock[GameClockUnit.Hour]:00}:" +
            $"{clock[GameClockUnit.TenMinutes]}{clock[GameClockUnit.Minute]}" + (Party.Searching ? " search" : "");
        text.DisplayString(canvas, 17, 15, LightGreen, 0, line);
    }
}
