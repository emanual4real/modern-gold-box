using ModernGoldBox.Core;
using ModernGoldBox.Core.Camp;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Formats;
using ModernGoldBox.Presentation;
using ModernGoldBox.Presentation.Menus;
using ModernGoldBox.Scripting;
using PoolOfRadiance.Core.Exploration;
using PoolOfRadiance.Formats.Scripting;

namespace PoolOfRadiance.Presentation;

/// <summary>
/// The 3D area screen: the windows (RES12.PAS:DrawViewWindows), the view (OVL26.PAS:ShowAreaView), the party list,
/// the location line and the command menu (OVL14.PAS:HandleWildernessKeys). With a script machine, a command runs the
/// area's step and search entries (OVL03.PAS:RunWilderness, 2318-2380), shown by the shared <see cref="ScriptPlayer"/>.
/// </summary>
public sealed class ExplorationScreen : IPoolCampView
{
    private const string Commands = "Area Cast View Encamp Search Look";
    private const byte White = 15, LightGreen = 10, LightCyan = 11, LightGray = 7, Brown = 6;
    private const int ViewPixels = 24, ViewSize = 88;
    // Unimplemented: other areas; New Phlan's pictures are in tile set 3.
    private const int TileSet = 3;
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
    private readonly IReadOnlyList<IPartyMember> party;
    private readonly PartyRosterPanel roster;
    private readonly ExplorationViewportBuilder viewports = new();
    private readonly PoolScriptMachine? scripts;
    private readonly ScriptPlayer player;
    private readonly Func<byte> gameSpeed;
    private double messageLeft;
    // HandleWildernessKeys clears the text window once, at the first key after a script wrote there (OVL14.PAS:471-474).
    private bool textShown;
    private bool scriptFailed;

    public ExplorationScreen(PoolOfRadianceGraphics graphics, CanvasText text, GeoMap map, IReadOnlyList<IPartyMember> party,
        PartyExploration exploration, PoolScriptMachine? scripts = null, Func<byte>? gameSpeed = null)
    {
        this.scripts = scripts;
        this.gameSpeed = gameSpeed ?? (() => 1);
        player = new ScriptPlayer(text) { Failed = _ => scriptFailed = true };
        this.graphics = graphics;
        this.text = text;
        this.map = map;
        this.party = party;
        roster = new PartyRosterPanel(text);
        menu = new(text, new HorizontalMenu());
        Party = exploration;
        if (scripts is not null)
        {
            scripts.WallAt = map.WallType;
        }
    }


    public PartyExploration Party { get; }

    // SelectedCharacter, which the scripts keep.
    private int Selected => scripts?.Memory.Party?.Selected ?? 0;

    public bool AreaMapShown { get; private set; }

    /// <summary>The message on the menu line, or null while the menu is there.</summary>
    public string? Message { get; private set; }

    /// <summary>A script is running or waiting for an answer; keys go to it.</summary>
    public bool ScriptRunning => player.Active;

    /// <summary>Encamp was chosen; the host makes camp and clears this.</summary>
    public bool CampRequested { get; set; }

    public void DrawCamp(IndexedCanvas canvas, int current)
    {
        Draw(canvas);
        CanvasText.ClearRect(canvas, 0, 24, 39, 24);
        roster.DisplayParty(canvas, party, current, InterfaceState.Camping, false);
    }

    public void Draw(IndexedCanvas canvas)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        canvas.Clear();
        PoolOfRadianceFrame.Window(canvas, graphics, 1, 1, 38, 22);
        PoolOfRadianceFrame.Window(canvas, graphics, 1, 17, 38, 22);
        PoolOfRadianceFrame.Window(canvas, graphics, 1, 1, 15, 15);
        PoolOfRadianceFrame.Window(canvas, graphics, 3, 3, 13, 13);
        DrawView(canvas);
        roster.DisplayParty(canvas, party, Selected, InterfaceState.View3D, false);
        DrawLocation(canvas);
        OpenMenu(canvas);
    }

    /// <summary>
    /// Draws the screen and runs the loaded script's setup entry (OVL03.PAS:RunWilderness, 2341-2343), for a new and a
    /// loaded game alike: the script's variables tell them apart.
    /// </summary>
    public void Start(IndexedCanvas canvas)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        Draw(canvas);
        if (scripts is null)
        {
            return;
        }
        // No command menu shows while the setup plays.
        CanvasText.ClearRect(canvas, 0, 24, 39, 24);
        Attach(canvas);
        player.Start(canvas, Entry(scripts, PoolScriptEntry.Initial));
        FinishScript(canvas);
    }

    /// <summary>
    /// A key: an arrow (<paramref name="extended"/>, with the DOS scan code 72 up, 80 down, 75 left, 77 right) moves,
    /// anything else goes to the command menu.
    /// </summary>
    public void PressKey(IndexedCanvas canvas, char key, bool extended)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        if (player.Active)
        {
            player.PressKey(canvas, key, extended);
            FinishScript(canvas);
            return;
        }
        Message = null;
        if (textShown)
        {
            CanvasText.ClearRect(canvas, 1, 17, 38, 22);
            textShown = false;
        }
        string? message = null;
        Action command;
        if (extended)
        {
            command = (int)key switch
            {
                72 => () => message = Party.Forward() == StepResult.Locked ? "Locked." : null,
                80 => Party.TurnAround,
                75 => Party.TurnLeft,
                77 => Party.TurnRight,
                _ => () => { },
            };
        }
        else if (menu.PressKey(canvas, key, false) is { } answer && !menu.Menu.ExtendedKey)
        {
            switch (answer)
            {
                case 0:
                    AreaMapShown = !AreaMapShown;
                    Redraw(canvas, null);
                    return;
                case 3:
                    CampRequested = true;
                    Redraw(canvas, null);
                    return;
                case 4:
                    command = Party.ToggleSearch;
                    break;
                case 5:
                    command = Party.Look;
                    break;
                default:
                    // Unimplemented: Cast and View (phase 2).
                    Redraw(canvas, "Not ported yet.");
                    return;
            }
        }
        else if (menu.IsOpen)
        {
            return;
        }
        else
        {
            Redraw(canvas, null);
            return;
        }

        if (scripts is null)
        {
            command();
            Redraw(canvas, message);
            return;
        }
        scriptFailed = false;
        Attach(canvas);
        player.Start(canvas, CommandScripts(scripts, canvas, () =>
        {
            command();
            Redraw(canvas, message);
        }));
        FinishScript(canvas);
    }

    /// <summary>Time passes: a message gives the line back to the menu, and a script's pause runs out.</summary>
    public void Advance(IndexedCanvas canvas, double elapsedMilliseconds)
    {
        if (player.Active)
        {
            player.Advance(canvas, elapsedMilliseconds);
            FinishScript(canvas);
            return;
        }
        if (Message is null || (messageLeft -= elapsedMilliseconds) > 0)
        {
            return;
        }
        Message = null;
        CanvasText.ClearRect(canvas, 0, 24, 39, 24);
        OpenMenu(canvas);
    }

    private void Attach(IndexedCanvas canvas)
    {
        player.Other = item => Show(canvas, item);
        // A script asks for a party member: Up is the one before, Down the one after, round the list.
        player.SelectAdjacent = key =>
        {
            if (scripts?.Memory.Party is { Members.Count: > 0 } members)
            {
                members.Selected = PartyOrder.Adjacent(members.Members.Count, members.Selected, key);
                roster.DisplayParty(canvas, party, Selected, InterfaceState.View3D, false);
            }
        };
    }

    // The step entry, the command itself, then the search entry.
    private IEnumerable<ScriptEvent> CommandScripts(PoolScriptMachine machine, IndexedCanvas canvas, Action command)
    {
        foreach (var item in Entry(machine, PoolScriptEntry.Step))
        {
            yield return item;
        }
        command();
        foreach (var item in Entry(machine, PoolScriptEntry.Search))
        {
            yield return item;
        }
    }

    // A command the machine does not have yet ends that entry; the party still moves.
    private IEnumerable<ScriptEvent> Entry(PoolScriptMachine machine, PoolScriptEntry entry)
    {
        Tell(machine.Memory);
        using var run = machine.Run(entry).GetEnumerator();
        while (true)
        {
            try
            {
                if (!run.MoveNext())
                {
                    break;
                }
            }
            catch (Exception exception) when (exception is NotSupportedException or InvalidOperationException or InvalidDataException)
            {
                scriptFailed = true;
                break;
            }
            // A script can walk the party while it talks, so the view follows it at each event.
            Follow(machine.Memory);
            yield return run.Current;
        }
        Follow(machine.Memory);
    }

    private void Follow(PoolScriptMemory memory)
    {
        if (memory.PartyMoved)
        {
            Party.Place(memory.Column, memory.Row, (int)memory.Facing);
            memory.PartyMoved = false;
        }
    }

    // What the engine keeps in the script's words before it runs (OVL03.PAS:RunAreaStep).
    // Unimplemented: the clock and the other words the engine writes.
    private void Tell(PoolScriptMemory memory)
    {
        memory.Column = Party.Column;
        memory.Row = Party.Row;
        memory.Facing = (MapFacing)Party.Facing;
        memory.WallAhead = map.WallType(Party.Column, Party.Row, (MapFacing)Party.Facing);
        memory.Event = map.EventAt(Party.Column, Party.Row);
        memory.PartyMoved = false;
        // Game variable 714, bit 0: the party is searching.
        memory[0x6DCA] = (ushort)(Party.Searching ? 1 : 0);
    }

    // Events the shared player leaves to the game.
    private void Show(IndexedCanvas canvas, ScriptEvent item)
    {
        switch (item)
        {
            case TextEvent or MenuEvent:
                break;
            case PictureEvent { Id: 255 }:
                DrawViewWindow(canvas);
                DrawLocation(canvas);
                break;
            case PictureEvent picture:
                ShowCloseUp(canvas, picture.Id);
                break;
            // OVL07.PAS:ShowEncounterPicture: the sprite at its distance in the view, and next to the party its close-up.
            case MonsterEvent monster:
                DrawViewWindow(canvas);
                if (graphics.Sprite(TileSet, monster.SpriteId) is var frames && monster.Distance < frames.Count)
                {
                    DungeonViewRenderer.DrawSprite(canvas, frames[monster.Distance]);
                }
                if (monster.Distance == 0)
                {
                    ShowCloseUp(canvas, monster.PictureId);
                }
                break;
            // RES06.PAS:550, DelayByGameSpeed: 225 milliseconds for each step of speed.
            case PauseEvent:
                CanvasText.ClearRect(canvas, 0, 24, 39, 24);
                player.Pause(gameSpeed() * 225);
                break;
        }
    }

    private void DrawViewWindow(IndexedCanvas canvas)
    {
        PoolOfRadianceFrame.Window(canvas, graphics, 3, 3, 13, 13);
        DrawView(canvas);
    }

    // OVL03.PAS:ShowCloseUpCommand and OVL07.PAS:ShowEncounterPicture: a PIC picture, or with a head in word $6DE1 that
    // head on the picture's body.
    private void ShowCloseUp(IndexedCanvas canvas, byte picture)
    {
        if (picture == 255)
        {
            return;
        }
        var head = scripts!.Memory[0x6DE1];
        if (head != 0xFF)
        {
            graphics.DrawHeadAndBody(canvas, TileSet, (byte)head, picture, 3, 3);
        }
        else if (graphics.CloseUp(TileSet, picture) is { } image)
        {
            canvas.Draw(image.Frames[0], image.PixelWidth, image.Height, ViewPixels, ViewPixels);
        }
    }

    // The script is over: the party list, the location and the command menu come back.
    private void FinishScript(IndexedCanvas canvas)
    {
        textShown = textShown || !player.BottomClear;
        if (player.Active)
        {
            return;
        }
        player.BottomClear = true;
        roster.DisplayParty(canvas, party, Selected, InterfaceState.View3D, false);
        DrawLocation(canvas);
        OpenMenu(canvas);
        if (scriptFailed)
        {
            scriptFailed = false;
            ShowMessage(canvas, "Not ported yet.");
        }
    }

    // The view, party list, location and menu again; the text window is left as it is.
    private void Redraw(IndexedCanvas canvas, string? message)
    {
        PoolOfRadianceFrame.Window(canvas, graphics, 3, 3, 13, 13);
        DrawView(canvas);
        roster.DisplayParty(canvas, party, Selected, InterfaceState.View3D, false);
        DrawLocation(canvas);
        OpenMenu(canvas);
        if (message is not null)
        {
            ShowMessage(canvas, message);
        }
    }

    private void ShowMessage(IndexedCanvas canvas, string message)
    {
        Message = message;
        messageLeft = MessageMilliseconds;
        CanvasText.ClearRect(canvas, 0, 24, 39, 24);
        text.DisplayString(canvas, 0, 24, LightGreen, 0, message);
    }

    private void OpenMenu(IndexedCanvas canvas)
    {
        CanvasText.ClearRect(canvas, 0, 24, 39, 24);
        // Six words, ordinals 0 to 5.
        menu.Menu.EnableChoices(5);
        menu.Open(canvas, "", Commands);
    }

    // RES09.PAS:DrawWindow: the inside is cleared and the frame drawn one cell outside it, from symbol $114.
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
    public void DrawLocation(IndexedCanvas canvas)
    {
        var clock = Party.Clock;
        LocationLine.Draw(canvas, text, LocationLine.Format(
            Party.Column, Party.Row, Party.Facing, clock[GameClockUnit.Hour],
            (clock[GameClockUnit.TenMinutes] * 10) + clock[GameClockUnit.Minute], searching: Party.Searching));
    }
}
