using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Core.Exploration;
using ChampionsOfKrynn.Formats.Maps;
using ChampionsOfKrynn.Presentation.Exploration;
using Microsoft.Xna.Framework.Input;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.MonoGame;

public sealed class MonoGameExploration
{
    private readonly ExplorationViewportService viewport = new();
    private ExplorationSession? session;
    private string mapLabel = "SYNTHETIC MAP";
    private KeyboardState previousKeyboard;

    public bool Started => session is not null;

    public bool ExitRequested { get; private set; }

    public void Start(
        CampSession camp,
        MonoGameExplorationStart? start = null)
    {
        ArgumentNullException.ThrowIfNull(camp);
        session = new(
            camp.Party,
            camp.Clock,
            start?.Map ?? CreateSyntheticMap(),
            start?.X ?? 8,
            start?.Y ?? 8,
            start?.Facing ?? MapFacing.North,
            new SystemRandom());
        mapLabel = start?.Label ?? "SYNTHETIC MAP";
        previousKeyboard = default;
        ExitRequested = false;
    }

    public void Update(KeyboardState keyboard)
    {
        if (session is null)
        {
            return;
        }

        if (Pressed(keyboard, Keys.W) ||
            Pressed(keyboard, Keys.Up))
        {
            session.Execute(ExplorationAction.MoveForward);
        }
        if (Pressed(keyboard, Keys.A) ||
            Pressed(keyboard, Keys.Left))
        {
            session.Execute(ExplorationAction.TurnLeft);
        }
        if (Pressed(keyboard, Keys.D) ||
            Pressed(keyboard, Keys.Right))
        {
            session.Execute(ExplorationAction.TurnRight);
        }
        if (Pressed(keyboard, Keys.X) ||
            Pressed(keyboard, Keys.Down))
        {
            session.Execute(ExplorationAction.TurnAround);
        }
        if (Pressed(keyboard, Keys.M))
        {
            session.Execute(ExplorationAction.ToggleAutomap);
        }
        if (Pressed(keyboard, Keys.S))
        {
            session.Execute(ExplorationAction.ToggleSearch);
        }
        if (Pressed(keyboard, Keys.B))
        {
            session.Execute(ExplorationAction.Bash);
        }
        if (Pressed(keyboard, Keys.P))
        {
            session.Execute(ExplorationAction.Pick);
        }
        if (Pressed(keyboard, Keys.K))
        {
            session.Execute(ExplorationAction.Knock);
        }
        if (Pressed(keyboard, Keys.Escape) ||
            Pressed(keyboard, Keys.Q))
        {
            ExitRequested = true;
        }

        previousKeyboard = keyboard;
    }

    public void Draw(MonoGameTextScreen screen)
    {
        if (session is null)
        {
            return;
        }

        screen.Clear();
        screen.Write(
            2,
            1,
            14,
            0,
            Truncate($"EXPLORATION - {mapLabel}", 36));
        screen.Write(
            2,
            2,
            10,
            0,
            Truncate(
                $"PARTY {string.Join(", ", session.Party.Members.Select(
                    member => member.Identity.Name))}",
                36));
        screen.Write(
            2,
            3,
            8,
            0,
            $"POS {session.Map.X},{session.Map.Y} " +
            $"FACE {FacingLabel(session.Map.Facing)} " +
            $"TIME {session.Clock[GameClockUnit.Hour]:00}:" +
            $"{session.Clock[GameClockUnit.TenMinutes] * 10:00} " +
            (session.Searching ? "SEARCH" : string.Empty));

        if (!session.AutomapVisible)
        {
            DrawViewport(screen, session);
        }
        DrawMap(screen, session);
        screen.Write(
            2,
            22,
            10,
            0,
            Truncate(session.Status, 36));
        screen.Write(
            2,
            23,
            8,
            0,
            "W/A/D MOVE-TURN  M MAP  S SEARCH");
        screen.Write(
            2,
            24,
            8,
            0,
            "B BASH P PICK K KNOCK  Q EXIT");
    }

    private static void DrawMap(
        MonoGameTextScreen screen,
        ExplorationSession session)
    {
        var radius = session.AutomapVisible ? 8 : 4;
        var left = Math.Max(0, session.Map.X - radius);
        var top = Math.Max(0, session.Map.Y - radius);
        var right = session.AutomapVisible
            ? 15
            : Math.Min(15, session.Map.X + radius);
        var bottom = session.AutomapVisible
            ? 15
            : Math.Min(15, session.Map.Y + radius);
        var screenLeft = session.AutomapVisible ? 12 : 28;

        for (var y = top; y <= bottom; y++)
        {
            var line = string.Create(
                right - left + 1,
                (left, right, y, session.Map),
                (buffer, state) =>
                {
                    for (var index = 0; index < buffer.Length; index++)
                    {
                        buffer[index] = HasWall(
                            state.Map,
                            state.left + index,
                            state.y)
                            ? '#'
                            : '.';
                    }
                });
            if (session.Map.Y == y)
            {
                var playerColumn =
                    session.Map.X - left;
                line = line.Remove(playerColumn, 1)
                    .Insert(
                        playerColumn,
                        FacingLetter(session.Map.Facing));
            }
            screen.Write(
                screenLeft,
                5 + y - top,
                session.AutomapVisible ? (byte)10 : (byte)7,
                0,
                line);
        }

        if (!session.AutomapVisible)
        {
            screen.Write(
                2,
                8,
                13,
                0,
                $"AHEAD: {WallLabel(session.Map.WallAhead)}");
            screen.Write(
                2,
                10,
                8,
                0,
                "M - SHOW FULL AUTOMAP");
        }
    }

    private void DrawViewport(
        MonoGameTextScreen screen,
        ExplorationSession session)
    {
        var view = viewport.Build(session.Map);
        screen.Write(2, 5, 11, 0, "DUNGEON VIEW");
        for (var row = 7; row <= 19; row++)
        {
            if (view.LeftWall != 0)
            {
                screen.Write(2, row, 7, 0, "#");
                screen.Write(3, row, 7, 0, "#");
            }
            if (view.RightWall != 0)
            {
                screen.Write(23, row, 7, 0, "#");
                screen.Write(24, row, 7, 0, "#");
            }
            if (view.FrontDistance >= 3)
            {
                var depth = row - 7;
                screen.Write(
                    4 + depth / 3,
                    row,
                    8,
                    0,
                    "/");
                screen.Write(
                    21 - depth / 3,
                    row,
                    8,
                    0,
                    "\\");
            }
        }

        if (view.FrontDistance >= 3)
        {
            screen.Write(10, 14, 8, 0, "...");
            return;
        }

        var width = view.FrontDistance switch
        {
            0 => 22,
            1 => 14,
            _ => 6,
        };
        var top = view.FrontDistance switch
        {
            0 => 7,
            1 => 10,
            _ => 12,
        };
        var height = view.FrontDistance switch
        {
            0 => 12,
            1 => 8,
            _ => 4,
        };
        var left = 13 - width / 2;
        var wallColor = view.FrontWall switch
        {
            1 => (byte)7,
            2 => (byte)6,
            _ => (byte)12,
        };
        var wallLine = new string('#', width);
        for (var row = top; row < top + height; row++)
        {
            screen.Write(
                left,
                row,
                wallColor,
                0,
                wallLine);
        }
    }

    private bool Pressed(
        KeyboardState keyboard,
        Keys key) =>
        keyboard.IsKeyDown(key) &&
        previousKeyboard.IsKeyUp(key);

    private static GeoMap CreateSyntheticMap()
    {
        var northEast = new byte[256];
        var southWest = new byte[256];
        var barriers = new byte[256];
        Array.Fill(barriers, (byte)0x55);
        for (var index = 0; index < 16; index++)
        {
            SetNorth(northEast, barriers, index, 0);
            SetSouth(southWest, barriers, index, 15);
            SetWest(southWest, barriers, 0, index);
            SetEast(northEast, barriers, 15, index);
        }

        SetDoorEast(northEast, southWest, barriers, 7, 7);
        return new(
            northEast,
            southWest,
            new byte[256],
            barriers);
    }

    private static void SetNorth(
        byte[] walls,
        byte[] barriers,
        int x,
        int y)
    {
        var offset = y * 16 + x;
        walls[offset] |= 0x10;
        barriers[offset] &= 0xfc;
    }

    private static void SetSouth(
        byte[] walls,
        byte[] barriers,
        int x,
        int y)
    {
        var offset = y * 16 + x;
        walls[offset] |= 0x10;
        barriers[offset] &= 0xcf;
    }

    private static void SetEast(
        byte[] walls,
        byte[] barriers,
        int x,
        int y)
    {
        var offset = y * 16 + x;
        walls[offset] |= 0x01;
        barriers[offset] &= 0xf3;
    }

    private static void SetWest(
        byte[] walls,
        byte[] barriers,
        int x,
        int y)
    {
        var offset = y * 16 + x;
        walls[offset] |= 0x01;
        barriers[offset] &= 0x3f;
    }

    private static void SetDoorEast(
        byte[] northEast,
        byte[] southWest,
        byte[] barriers,
        int x,
        int y)
    {
        SetEast(northEast, barriers, x, y);
        SetWest(southWest, barriers, x + 1, y);
        barriers[y * 16 + x] =
            checked((byte)(barriers[y * 16 + x] | 0x08));
        barriers[y * 16 + x + 1] =
            checked((byte)(barriers[y * 16 + x + 1] | 0x80));
    }

    private static bool HasWall(
        ExplorationMapState map,
        int x,
        int y)
    {
        var offset = y * 16 + x;
        return map.Map.NorthEastWalls.Span[offset] != 0 ||
            map.Map.SouthWestWalls.Span[offset] != 0;
    }

    private static string FacingLabel(MapFacing facing) =>
        facing switch
        {
            MapFacing.North => "NORTH",
            MapFacing.East => "EAST",
            MapFacing.South => "SOUTH",
            MapFacing.West => "WEST",
            _ => "?",
        };

    private static string FacingLetter(MapFacing facing) =>
        facing switch
        {
            MapFacing.North => "N",
            MapFacing.East => "E",
            MapFacing.South => "S",
            MapFacing.West => "W",
            _ => "?",
        };

    private static string WallLabel(byte wall) =>
        wall == 0 ? "OPEN" : $"WALL {wall}";

    private static string Truncate(
        string value,
        int length) =>
        value.Length <= length
            ? value
            : value[..length];
}
