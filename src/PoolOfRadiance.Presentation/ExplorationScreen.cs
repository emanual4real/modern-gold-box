using ModernGoldBox.Core;
using ModernGoldBox.Core.Camp;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Exploration;
using ModernGoldBox.Core.Items;
using ModernGoldBox.Formats;
using ModernGoldBox.Presentation;
using ModernGoldBox.Presentation.Menus;
using ModernGoldBox.Scripting;
using PoolOfRadiance.Core.Combat;
using PoolOfRadiance.Core.Characters;
using PoolOfRadiance.Core.Exploration;
using PoolOfRadiance.Formats.Saves;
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
    // Game variables 253 and 254, the view colors outside and inside; and 4AF9 and 4AFC plus the slot, the wall set of each slot (OVL17.PAS:728-733).
    private const ushort OutsideViewAddress = 0x49FD, InsideViewAddress = 0x49FE,
        WallBlockAddress = 0x4AF9, WallSlotAddress = 0x4AFC, MapBlockAddress = 0x49C5;
    // POOLVARS.PAS:1076, WallViewIdTable: two equal groups of eight.
    private static readonly byte[] ViewColors = [0, 15, 12, 11, 13, 10, 9, 14];

    // Without scripts, New Phlan's colors: those its script stores for the sky by day and night and for a ceiling.
    private const byte DaySky = 11, NightSky = 0, InteriorCeiling = 12;

    // OVL29.PAS:DrawWallMap: the party arrow is $100, the wall combinations from $104.
    private static readonly AreaMapSymbols AreaMap = new(260, 256);

    private readonly PoolOfRadianceGraphics graphics;
    private readonly CanvasText text;
    private readonly HorizontalMenuView menu;
    private readonly Func<int, byte, GeoMap>? maps;
    private GeoMap map;
    private readonly IReadOnlyList<IPartyMember> party;
    private readonly PartyRosterPanel roster;
    private readonly ExplorationViewportBuilder viewports = new();
    private readonly PoolScriptMachine? scripts;
    private readonly ScriptPlayer player;
    private readonly Func<byte> gameSpeed;
    private readonly BaseItemTable? items;
    private readonly IRandom random;
    private PoolFight? battle;
    private readonly ExploredCells explored;
    private double messageLeft;
    // HandleWildernessKeys clears the text window once, at the first key after a script wrote there (OVL14.PAS:471-474).
    private bool textShown;
    private bool scriptFailed;

    public ExplorationScreen(PoolOfRadianceGraphics graphics, CanvasText text, GeoMap map, IReadOnlyList<IPartyMember> party,
        PartyExploration exploration, PoolScriptMachine? scripts = null, Func<byte>? gameSpeed = null,
        Func<int, byte, GeoMap>? maps = null, BaseItemTable? items = null, IRandom? random = null,
        ExploredCells? explored = null)
    {
        this.explored = explored ?? new();
        this.items = items;
        this.random = random ?? new SystemRandom();
        this.scripts = scripts;
        this.maps = maps;
        this.gameSpeed = gameSpeed ?? (() => PoolGameSave.DefaultGameSpeed);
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
            scripts.WallAt = (column, row, facing) => this.map.WallType(column, row, facing);
        }
    }


    public PartyExploration Party { get; }

    // SelectedCharacter, which the scripts keep.
    private int Selected => scripts?.Memory.Party?.Selected ?? 0;

    private int TileSet => scripts?.Memory.TileSet ?? 3;

    public bool AreaMapShown { get; private set; }

    /// <summary>The message on the menu line, or null while the menu is there.</summary>
    public string? Message { get; private set; }

    /// <summary>A script is running or waiting for an answer; keys go to it.</summary>
    public bool ScriptRunning => player.Active;

    /// <summary>A script waits for a typed answer, so the host passes characters rather than menu keys.</summary>
    public bool TakesText => player.TakesText;

    /// <summary>Encamp was chosen; the host makes camp and clears this.</summary>
    public bool CampRequested { get; set; }

    /// <summary>
    /// A script opened a shop or temple; the host runs it and calls <see cref="EndVisit"/>.
    /// </summary>
    public ShopTempleKind? VisitRequested { get; private set; }

    /// <summary>
    /// A script opened the party menu as a training hall of these classes; the host runs it and calls
    /// <see cref="EndVisit"/>.
    /// </summary>
    public byte? TrainingRequested { get; private set; }

    /// <summary>A script found the party treasure; the host runs its menu and calls <see cref="EndVisit"/>.</summary>
    public bool TreasureRequested { get; private set; }

    // The close-up last shown, which a shop or temple keeps on screen (RES12.PAS:RedrawView).
    private byte closeUp = 255;

    /// <summary>The shop or temple is left: the area again, and the script goes on.</summary>
    public void EndVisit(IndexedCanvas canvas)
    {
        VisitRequested = null;
        TrainingRequested = null;
        TreasureRequested = false;
        // OVL03.PAS:2109, RedrawView: the party menu covered the whole screen.
        canvas.Clear();
        Draw(canvas);
        CanvasText.ClearRect(canvas, 0, 24, 39, 24);
        closeUp = 255;
        Attach(canvas);
        player.Release(canvas);
        FinishScript(canvas);
    }

    /// <summary>The fight a script started is on screen; a key leaves it.</summary>
    public bool BattleShown => battle is not null;

    // Unimplemented: the fight; a key goes back to the area, where the script stops.
    private void LeaveBattle(IndexedCanvas canvas)
    {
        battle = null;
        canvas.Clear();
        Draw(canvas);
        CanvasText.ClearRect(canvas, 0, 24, 39, 24);
        closeUp = 255;
        Attach(canvas);
        player.Release(canvas);
        FinishScript(canvas);
    }

    public void DrawVisit(IndexedCanvas canvas, int current)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        canvas.Clear();
        PoolOfRadianceFrame.Window(canvas, graphics, 1, 1, 38, 22);
        PoolOfRadianceFrame.Window(canvas, graphics, 1, 17, 38, 22);
        PoolOfRadianceFrame.Window(canvas, graphics, 1, 1, 15, 15);
        PoolOfRadianceFrame.Window(canvas, graphics, 3, 3, 13, 13);
        if (closeUp == 255)
        {
            DrawView(canvas);
        }
        else
        {
            ShowCloseUp(canvas, closeUp);
        }
        roster.DisplayParty(canvas, party, current, InterfaceState.ShopTemple, false);
    }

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
        if (scripts is null)
        {
            Draw(canvas);
            return;
        }
        RestoreArea(scripts.Memory);
        Draw(canvas);
        // No command menu shows while the setup plays.
        CanvasText.ClearRect(canvas, 0, 24, 39, 24);
        Attach(canvas);
        player.TextDelay = gameSpeed();
        player.Start(canvas, Setup(scripts, canvas));
        FinishScript(canvas);
    }

    /// <summary>
    /// A key: an arrow (<paramref name="extended"/>, with the DOS scan code 72 up, 80 down, 75 left, 77 right) moves,
    /// anything else goes to the command menu.
    /// </summary>
    public void PressKey(IndexedCanvas canvas, char key, bool extended)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        if (battle is not null)
        {
            LeaveBattle(canvas);
            return;
        }
        if (player.Active)
        {
            player.PressKey(canvas, key, extended);
            FinishScript(canvas);
            return;
        }
        ClearForCommand(canvas);
        if (extended)
        {
            Arrow(canvas, key);
        }
        else if (menu.PressKey(canvas, key, false) is { } answer && !menu.Menu.ExtendedKey)
        {
            Choose(canvas, answer);
        }
        else if (!menu.IsOpen)
        {
            Redraw(canvas, null);
        }
    }

    /// <summary>
    /// A click: on the view it is the arrow of that square, on the party list it chooses a member, and on the menu line
    /// it picks the word.
    /// </summary>
    public void PressClick(IndexedCanvas canvas, int column, int row)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        if (battle is not null)
        {
            LeaveBattle(canvas);
            return;
        }
        if (player.Active)
        {
            player.PressClick(canvas, column, row);
            FinishScript(canvas);
            return;
        }
        if (column is >= 17 and <= 38 && row >= 4 && row - 4 < party.Count)
        {
            if (scripts?.Memory.Party is { } members)
            {
                members.Selected = row - 4;
                roster.DisplayParty(canvas, party, Selected, InterfaceState.View3D, false);
            }
            return;
        }
        var context = new MenuClickContext { Interface = InterfaceState.View3D, ExtendedMode = true };
        if (menu.PressClick(canvas, column, row, context) is not { } click)
        {
            return;
        }
        ClearForCommand(canvas);
        if (click.Extended)
        {
            Arrow(canvas, (char)click.Value);
        }
        else
        {
            Choose(canvas, click.Value);
        }
    }

    private void ClearForCommand(IndexedCanvas canvas)
    {
        Message = null;
        if (textShown)
        {
            CanvasText.ClearRect(canvas, 1, 17, 38, 22);
            textShown = false;
        }
    }

    // OVL14.PAS, HandleWildernessKeys: the arrow keys by their scan codes.
    private void Arrow(IndexedCanvas canvas, char code)
    {
        switch ((int)code)
        {
            case 72:
                Command(canvas, () => StepForward());
                break;
            case 80:
                Command(canvas, () => Turn(Party.TurnAround));
                break;
            case 75:
                Command(canvas, () => Turn(Party.TurnLeft));
                break;
            case 77:
                Command(canvas, () => Turn(Party.TurnRight));
                break;
            default:
                Command(canvas, () => Turn(() => { }));
                break;
        }
    }

    private void Choose(IndexedCanvas canvas, byte word)
    {
        switch (word)
        {
            case 0:
                AreaMapShown = !AreaMapShown;
                Redraw(canvas, null);
                break;
            case 3:
                CampRequested = true;
                Redraw(canvas, null);
                break;
            case 4:
                Command(canvas, () => Turn(Party.ToggleSearch));
                break;
            case 5:
                Command(canvas, () => Turn(Party.Look));
                break;
            default:
                // Unimplemented: Cast and View (phase 2).
                Redraw(canvas, "Not ported yet.");
                break;
        }
    }

    private static IEnumerable<ScriptEvent> Turn(Action act)
    {
        act();
        yield break;
    }

    // OVL14.PAS, DoWildernessMenu: a step, or the choices before a locked door.
    private IEnumerable<ScriptEvent> StepForward()
    {
        if (Party.Forward() != StepResult.Locked)
        {
            yield break;
        }
        var members = party.OfType<PoolCharacter>().ToList();
        if (Party.DoorMenu(members) is not { } options)
        {
            yield break;
        }
        // OVL14.PAS:517, ReadPromptChoice: 'Locked. ' stands before the choices on the menu line.
        var menu = new MenuEvent(
            Vertical: false, string.Empty, LockedDoorRules.MenuText(options).Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            Label = "Locked. ",
        };
        yield return menu;
        if (menu.Options[menu.Choice] is var word && Party.TryDoor(word[0], members, random))
        {
            Party.Forward();
        }
    }

    // The command, inside the area's step and search entries when there is a script.
    private void Command(IndexedCanvas canvas, Func<IEnumerable<ScriptEvent>> command)
    {
        IEnumerable<ScriptEvent> Act()
        {
            foreach (var item in command())
            {
                yield return item;
            }
            Redraw(canvas, null);
        }

        scriptFailed = false;
        Attach(canvas);
        player.TextDelay = gameSpeed();
        player.Start(canvas, scripts is null ? Act() : CommandScripts(scripts, canvas, Act));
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

    // OVL17.PAS:681-699, LoadGame: the map and the wall sets the variables name; a new game's are all zero.
    private void RestoreArea(PoolScriptMemory memory)
    {
        if (maps is not null)
        {
            map = maps(memory.TileSet, (byte)memory[MapBlockAddress]);
            Party.ForgetDoors();
        }
        for (var slot = 1; slot <= 3; slot++)
        {
            var (block, first) = (memory[(ushort)(WallBlockAddress + slot)], memory[(ushort)(WallSlotAddress + slot)]);
            if (first is >= 1 and <= 3 && block <= byte.MaxValue)
            {
                graphics.LoadWallSet(memory.TileSet, (byte)block, first);
            }
        }
    }

    // The setup entry, and the area step when it starts another block.
    private IEnumerable<ScriptEvent> Setup(PoolScriptMachine machine, IndexedCanvas canvas)
    {
        machine.BlockStarted = false;
        foreach (var item in Entry(machine, PoolScriptEntry.Initial))
        {
            yield return item;
        }
        if (machine.BlockStarted)
        {
            foreach (var item in AreaStep(machine, canvas))
            {
                yield return item;
            }
        }
    }

    // OVL03.PAS:RunWilderness (2362-2385): the step entry, the command itself, then the search entry. An entry that starts
    // another block gives way to the area step, and the command is dropped.
    private IEnumerable<ScriptEvent> CommandScripts(
        PoolScriptMachine machine, IndexedCanvas canvas, Func<IEnumerable<ScriptEvent>> command)
    {
        machine.BeginCommand();
        foreach (var item in Entry(machine, PoolScriptEntry.Step))
        {
            yield return item;
        }
        if (!machine.BlockStarted)
        {
            foreach (var item in command())
            {
                yield return item;
            }
            foreach (var item in Entry(machine, PoolScriptEntry.Search))
            {
                yield return item;
            }
        }
        if (machine.BlockStarted)
        {
            foreach (var item in AreaStep(machine, canvas))
            {
                yield return item;
            }
        }
    }

    // OVL03.PAS:RunAreaStep (2247-2292): a new block's setup, step and search entries, again while one starts another.
    // Unimplemented: the map pages of the land, and the area doors.
    private IEnumerable<ScriptEvent> AreaStep(PoolScriptMachine machine, IndexedCanvas canvas)
    {
        do
        {
            var selected = Selected;
            foreach (var item in Entry(machine, PoolScriptEntry.Initial))
            {
                yield return item;
            }
            DrawViewWindow(canvas);
            DrawLocation(canvas);
            machine.BlockStarted = false;
            foreach (var item in Entry(machine, PoolScriptEntry.Step))
            {
                yield return item;
            }
            if (!machine.BlockStarted)
            {
                foreach (var item in Entry(machine, PoolScriptEntry.Search))
                {
                    yield return item;
                }
                if (machine.Memory.Party is { } members && selected < members.Members.Count)
                {
                    members.Selected = selected;
                }
            }
        }
        while (machine.BlockStarted);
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
    // Unimplemented: some of the words the engine writes.
    private void Tell(PoolScriptMemory memory)
    {
        memory.Column = Party.Column;
        memory.Row = Party.Row;
        memory.Facing = (MapFacing)Party.Facing;
        memory.WallAhead = map.WallType(Party.Column, Party.Row, (MapFacing)Party.Facing);
        memory.Event = map.EventAt(Party.Column, Party.Row);
        memory.PartyMoved = false;
        memory.SetClock(Party.Clock.Snapshot());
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
            case MapLoadedEvent loaded when maps is not null:
                map = maps(TileSet, loaded.Id);
                Party.ForgetDoors();
                break;
            case WallSetsEvent walls:
                LoadWallSets(walls.Loads);
                break;
            case ShopVisitEvent:
                VisitRequested = ShopTempleKind.Shop;
                player.Hold();
                break;
            case TempleVisitEvent:
                VisitRequested = ShopTempleKind.Temple;
                player.Hold();
                break;
            // Fights are fought on the dungeon map; without the items or on a land map the script just stops.
            case BattleEvent fight when items is not null:
                battle = new PoolBattleScreen(graphics, text).Show(
                    canvas, fight, map, Party.Column, Party.Row, (MapFacing)Party.Facing, items, random);
                player.Hold();
                break;
            case TreasureFoundEvent:
                TreasureRequested = true;
                player.Hold();
                break;
            case PartyChangedEvent:
                roster.DisplayParty(canvas, party, Selected, InterfaceState.View3D, false);
                break;
            case TrainingHallEvent hall:
                TrainingRequested = hall.Classes;
                player.Hold();
                break;
            // The script has ended; the host makes camp as for the Encamp command.
            // DECIDED (user, 2026-12-29): OVL03.PAS:2111-2116 camps at once; the port camps when the rest of the player's command (its
            // other script entries) is over.
            case CampVisitEvent:
                CampRequested = true;
                break;
            case PictureEvent { Id: 255 }:
                closeUp = 255;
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
            // DECIDED (user, 2026-12-29): paced as in DKK; RES06.PAS:550, DelayByGameSpeed waits 225 milliseconds a step.
            case PauseEvent:
                CanvasText.ClearRect(canvas, 0, 24, 39, 24);
                player.Pause(gameSpeed() * 100);
                break;
        }
    }

    // OVL29.PAS:LoadWallSet (486-545) records the block and first slot of a load, for the saved game.
    private void LoadWallSets(IReadOnlyList<WallSetLoad> loads)
    {
        foreach (var load in loads)
        {
            // An emptied slot keeps -1 and -1.
            var records = load.Block is { } block
                ? WallSetRules.SlotRecords(load.Slot, graphics.LoadWallSet(TileSet, block, load.Slot), block)
                : [(load.Slot, -1, -1)];
            foreach (var (slot, kept, first) in records)
            {
                scripts!.Memory[(ushort)(WallBlockAddress + slot)] = unchecked((ushort)kept);
                scripts.Memory[(ushort)(WallSlotAddress + slot)] = unchecked((ushort)first);
            }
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
        closeUp = picture;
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
        messageLeft = Math.Max(1, (int)gameSpeed()) * 100;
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
        var mapId = (byte)(scripts?.Memory[MapBlockAddress] ?? 0);
        explored.Mark(mapId, Party.Column, Party.Row);
        byte WallType(int x, int y, MapFacing side) => map.WallType(x, y, side);
        if (AreaMapShown)
        {
            DungeonViewRenderer.DrawAreaMap(canvas, graphics, AreaMap, WallType, Party.Column, Party.Row,
                (MapFacing)Party.Facing, (x, y) => explored.Contains(mapId, x, y));
            return;
        }
        // OVL29.PAS:DrawWallDescriptors: the ceiling or sky, a black line, two gray lines and the floor.
        var interior = map.EventAt(Party.Column, Party.Row) > 0x7F;
        // OVL26.PAS:139-143: the script names the color.
        var sky = scripts is not null
            ? ViewColors[scripts.Memory[interior ? InsideViewAddress : OutsideViewAddress] & 7]
            : interior ? InteriorCeiling : Party.Clock[GameClockUnit.Hour] >= 14 ? NightSky : DaySky;
        canvas.Fill(ViewPixels, ViewPixels, ViewSize, 43, sky);
        canvas.Fill(ViewPixels, ViewPixels + 43, ViewSize, 1, 0);
        canvas.Fill(ViewPixels, ViewPixels + 44, ViewSize, 2, LightGray);
        canvas.Fill(ViewPixels, ViewPixels + 46, ViewSize, 42, Brown);
        // OVL29.PAS:WallIdAt: script blocks 0 and 10 have no walls off the map; others wrap round.
        DungeonViewRenderer.DrawWalls(canvas, graphics, viewports.Build(Party.Column, Party.Row, (MapFacing)Party.Facing,
            WallType, outsideIsEmpty: (scripts?.Block ?? 0) is 0 or 10));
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
