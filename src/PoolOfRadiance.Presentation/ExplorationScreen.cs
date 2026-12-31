using ModernGoldBox.Core;
using ModernGoldBox.Core.Camp;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Exploration;
using ModernGoldBox.Core.Items;
using ModernGoldBox.Formats;
using ModernGoldBox.Presentation;
using ModernGoldBox.Presentation.Menus;
using ModernGoldBox.Scripting;
using PoolOfRadiance.Core;
using PoolOfRadiance.Core.Combat;
using PoolOfRadiance.Core.Characters;
using PoolOfRadiance.Core.Exploration;
using PoolOfRadiance.Formats.Saves;
using PoolOfRadiance.Formats.Maps;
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
    // POOLVARS.PAS:922: the map of the land has no Area.
    private const string LandCommands = "Cast View Encamp Search Look";
    private const int MarkerFrames = 6;
    // The river's clearing: nine views of it (POOLVARS.PAS:1014-1018, DoorViewColumns and DoorViewRows).
    private static readonly (int Column, int Row)[] RiverViews =
        [(17, 15), (17, 15), (17, 15), (19, 20), (19, 20), (19, 20), (23, 25), (23, 25), (23, 25)];
    private const byte White = 15, LightGreen = 10, LightCyan = 11, LightGray = 7, Brown = 6;
    private const int ViewPixels = 24, ViewSize = 88;
    // Game variables 253 and 254, the view colors outside and inside; and 4AF9 and 4AFC plus the slot, the wall set of each slot (OVL17.PAS:728-733).
    private const ushort OutsideViewAddress = 0x49FD, InsideViewAddress = 0x49FE,
        WallBlockAddress = 0x4AF9, WallSlotAddress = 0x4AFC, MapBlockAddress = 0x49C5;
    private const byte CampPicture = 0x1D, LootPicture = 1;
    // GameVars2 word 725: the step would leave the map.
    private const ushort MapEdgeAddress = 0x6DD5;
    // POOLVARS.PAS:646, VarNoCasting: no magic works in the area.
    private const ushort NoCastingAddress = 0x49E5;
    // Game words 240 and 241: the square before the command, which scripts send the party back to.
    private const ushort PreviousColumnAddress = 0x49F0, PreviousRowAddress = 0x49F1;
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
    private PoolBattleScreen? battle;
    private BattleEvent? fighting;
    private readonly ExploredCells explored;
    private double messageLeft;
    // HandleWildernessKeys clears the text window once, at the first key after a script wrote there (OVL14.PAS:471-474).
    private bool textShown;
    private bool scriptFailed;
    private bool pictureCleared;
    private bool beforeCampRun;
    private int markerFrame;
    // The Look command is running the search script, which sees the party as searching.
    private bool looking;
    private string? commandMessage;
    // The ending or the river's clearing while it plays, and the time left of its step.
    private IEnumerator<double>? animation;
    private double animationLeft;
    // The river has been seen clearing, before the script sets the word that says so.
    private bool riverCleared;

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
            scripts.EventAt = (column, row) => this.map.EventAt(column, row);
        }
    }


    public PartyExploration Party { get; }

    // SelectedCharacter, which the scripts keep.
    private int Selected => scripts?.Memory.Party?.Selected ?? 0;

    private int TileSet => scripts?.Memory.TileSet ?? 3;

    // The page of the map of the land on the screen, or null in a 3D area.
    private int? LandPage => scripts?.LandPage;

    public bool AreaMapShown { get; private set; }

    /// <summary>The message on the menu line, or null while the menu is there.</summary>
    public string? Message { get; private set; }

    /// <summary>A script is running or waiting for an answer; keys go to it.</summary>
    public bool ScriptRunning => player.Active;

    /// <summary>A script waits for a typed answer, so the host passes characters rather than menu keys.</summary>
    public bool TakesText => player.TakesText;

    /// <summary>A script's damage destroyed the party, and its screen has been answered; the host ends the game.</summary>
    public bool PartyLost => scripts is { PartyDestroyed: true } && !player.Active;

    /// <summary>Encamp was chosen; the host makes camp and clears this.</summary>
    public bool CampRequested { get; set; }

    /// <summary>View was chosen: the host shows the selected member's sheet, then draws this screen again.</summary>
    public bool ViewRequested { get; set; }

    /// <summary>Cast was chosen; the host opens the casting screen and clears this.</summary>
    public bool CastRequested { get; set; }

    /// <summary>In a fight whose viewer may use an item: told which; else null.</summary>
    public Action<int>? ViewUse => battle is { ViewMayUse: true } shown ? shown.UseViewed : null;

    /// <summary>The fight's Use asked for the view.</summary>
    public bool ViewItemsFirst => battle?.ViewItemsFirst ?? false;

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

    /// <summary>The fight the found treasure follows, or null when the script laid it out with none.</summary>
    public PoolBattleResult? BattleResult { get; private set; }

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

    /// <summary>The fight a script started is on screen.</summary>
    public bool BattleShown => battle is not null;

    /// <summary>Developer mode, in which a fight takes the Alt-X victory cheat.</summary>
    public bool DeveloperUnlocked { get; init; }

    /// <summary>Told each sound of the area (<see cref="PoolSounds"/>).</summary>
    public Action<ushort>? Sound { get; set; }

    /// <summary>Told each sound of a fight, which may play on through an animation (<see cref="PoolSounds.Held"/>).</summary>
    public Action<ushort>? BattleSound { get; set; }

    /// <summary>Told the new game speed when a fight's Speed command changes it.</summary>
    public Action<byte>? SpeedChanged { get; set; }

    // The area again, and the script settles the fight.
    private void LeaveBattle(IndexedCanvas canvas)
    {
        fighting!.Fought = battle!.Over;
        fighting.Dropped.AddRange(battle.Fight?.Dropped ?? []);
        fighting.AllyAttacked = battle.Fight?.AllyAttacked == true;
        Party.PassFight(battle.Fight?.RoundsPassed ?? 0);
        battle.Close();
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

    // RES12.PAS:1614-1619, RedrawView after a fight and over found treasure (OVL05.PAS, EndBattle's view mode 6): PIC block 1.
    // Unimplemented: its animation; the first frame stands.
    public void DrawLoot(IndexedCanvas canvas, int current)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        canvas.Clear();
        PoolOfRadianceFrame.Window(canvas, graphics, 1, 1, 38, 22);
        PoolOfRadianceFrame.Window(canvas, graphics, 1, 17, 38, 22);
        PoolOfRadianceFrame.Window(canvas, graphics, 1, 1, 15, 15);
        PoolOfRadianceFrame.Window(canvas, graphics, 3, 3, 13, 13);
        if (graphics.CloseUp(TileSet, LootPicture) is { } hoard)
        {
            canvas.Draw(hoard.Frames[0], hoard.PixelWidth, hoard.Height, ViewPixels, ViewPixels);
        }

        roster.DisplayParty(canvas, party, current, InterfaceState.Loot, false);
    }

    public void DrawArea(IndexedCanvas canvas)
    {
        Draw(canvas);
        CanvasText.ClearRect(canvas, 0, 24, 39, 24);
    }

    public void DrawCamp(IndexedCanvas canvas, int current)
    {
        Draw(canvas);
        CanvasText.ClearRect(canvas, 0, 24, 39, 24);
        roster.DisplayParty(canvas, party, current, InterfaceState.Camping, false);
        // RES12.PAS:1593-1599, RedrawView in camp: the camp fire, PIC block $1D.
        // Unimplemented: its animation; the first frame stands.
        if (graphics.CloseUp(TileSet, CampPicture) is { } fire)
        {
            canvas.Draw(fire.Frames[0], fire.PixelWidth, fire.Height, ViewPixels, ViewPixels);
        }
    }

    /// <summary>
    /// Runs the area's entry before a camp (OVL03.PAS:RunCamp). True when it is over and the host can make camp.
    /// </summary>
    public bool ReadyToCamp(IndexedCanvas canvas)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        if (scripts is not null && !beforeCampRun)
        {
            beforeCampRun = true;
            RunEntry(canvas, PoolScriptEntry.BeforeCamp);
        }
        if (player.Active || PartyLost)
        {
            return false;
        }
        beforeCampRun = false;
        return true;
    }

    /// <summary>Runs the area's entry for a camp that was broken up.</summary>
    public void CampInterrupted(IndexedCanvas canvas)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        if (scripts is not null)
        {
            RunEntry(canvas, PoolScriptEntry.CampInterrupted);
        }
    }

    private void RunEntry(IndexedCanvas canvas, PoolScriptEntry entry)
    {
        IEnumerable<ScriptEvent> Run(PoolScriptMachine machine)
        {
            machine.BlockStarted = false;
            foreach (var item in Entry(machine, entry))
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

        scriptFailed = false;
        Attach(canvas);
        player.TextDelay = gameSpeed();
        player.Start(canvas, Run(scripts!));
        FinishScript(canvas);
    }

    public void Draw(IndexedCanvas canvas)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        // A sheet viewed in a fight closes back onto the arena.
        if (battle is not null)
        {
            battle.CloseView(canvas);
            return;
        }
        canvas.Clear();
        PoolOfRadianceFrame.Window(canvas, graphics, 1, 1, 38, 22);
        PoolOfRadianceFrame.Window(canvas, graphics, 1, 17, 38, 22);
        DrawViewWindow(canvas);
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
        riverCleared = false;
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
        if (animation is not null)
        {
            return;
        }
        if (battle is not null)
        {
            if (battle.Over)
            {
                LeaveBattle(canvas);
            }
            else
            {
                battle.PressKey(canvas, key, extended);
            }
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
            Choose(canvas, Word(answer));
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
        if (animation is not null)
        {
            return;
        }
        if (battle is not null)
        {
            if (battle.Over)
            {
                LeaveBattle(canvas);
            }
            else
            {
                battle.PressClick(canvas, column, row);
            }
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
            Choose(canvas, Word((byte)click.Value));
        }
    }

    // OVL03.PAS:DrawGlyphRunCommand (2140-2160): white glyphs from the text cursor, which goes down a row. Below row 13
    // after command 61 they go to column 2, row 5.
    private void DrawGlyphs(IndexedCanvas canvas, GlyphRunEvent run)
    {
        var (column, row) = player.Cursor;
        if (run.InPictureWindow && row > 13)
        {
            (column, row) = (2, 5);
            pictureCleared = true;
        }
        foreach (var glyph in run.Glyphs)
        {
            text.RenderChar(canvas, column++, row, White, 0, 1, glyph, isAscii: false);
        }
        player.Cursor = (column, row + 1);
        textShown = true;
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
            // OVL14.PAS:441-450: on the map each arrow is a step that way.
            case 72 or 75 or 77 or 80 when LandPage is not null:
                Party.Face((int)code switch { 72 => 0, 77 => 2, 80 => 4, _ => 6 });
                Command(canvas, March);
                break;
            case 72:
                Command(canvas, StepForward, stepping: true);
                break;
            // OVL14.PAS:391-410: a turn runs none of the area's scripts.
            case 80:
                Party.TurnAround();
                Redraw(canvas, null);
                break;
            case 75:
                Party.TurnLeft();
                Sound?.Invoke(PoolSounds.Step);
                Redraw(canvas, null);
                break;
            case 77:
                Party.TurnRight();
                Sound?.Invoke(PoolSounds.Step);
                Redraw(canvas, null);
                break;
            // OVL14.PAS:412 and OVL19.PAS:1172-1204, UpdateSelectedCharacter: Home the member before, End the one after.
            // DECIDED (user, 2026-12-27): as in camp, another key does nothing; the source chooses the first.
            case 71 or 79 when scripts?.Memory.Party is { Members.Count: > 0 } members:
                members.Selected = PartyOrder.Adjacent(members.Members.Count, members.Selected, (byte)(code == 71 ? 72 : 80));
                roster.DisplayParty(canvas, party, Selected, InterfaceState.View3D, false);
                Redraw(canvas, null);
                break;
            default:
                Redraw(canvas, null);
                break;
        }
    }

    // OVL14.PAS:DoWildernessMenu (562-571) and CheckMapCell: a step on the map, unless the step script stopped it.
    private IEnumerable<ScriptEvent> March()
    {
        var machine = scripts!;
        if (MoveCancelled() || machine.LandPage is not { } page)
        {
            yield break;
        }
        var memory = machine.Memory;
        var (result, column, row) = LandMap.Step(
            page, memory[LandMap.ColumnAddress], memory[LandMap.RowAddress], Party.Facing, address => memory[address]);
        if (result == LandStep.River)
        {
            commandMessage = "The river's stench drives you back.";
        }
        else if (result == LandStep.Moved)
        {
            memory[LandMap.ColumnAddress] = (ushort)column;
            memory[LandMap.RowAddress] = (ushort)row;
            Party.March();
            // OVL03.PAS:2375-2377: the party's square changed.
            Sound?.Invoke(PoolSounds.Step);
        }
    }

    // OVL14.PAS:498 and 565: 255 in the word stops this move only.
    private bool MoveCancelled()
    {
        if (scripts is null || scripts.Memory[PoolScriptMachine.MoveCancelAddress] < 0xFF)
        {
            return false;
        }
        scripts.Memory[PoolScriptMachine.MoveCancelAddress] = 0;
        return true;
    }

    private void Choose(IndexedCanvas canvas, byte word)
    {
        switch (word)
        {
            // PORT DEFECT: OVL14.PAS:359-365 flashes 'Not Here' and keeps the view where the area's word 251 forbids the area
            // map; the port switches to it anywhere.
            case 0:
                AreaMapShown = !AreaMapShown;
                Redraw(canvas, null);
                break;
            // OVL14.PAS:366-368 and 434: the camp's casting.
            case 1:
                CastRequested = true;
                Redraw(canvas, null);
                break;
            case 2:
                ViewRequested = true;
                Redraw(canvas, null);
                break;
            case 3:
                CampRequested = true;
                Redraw(canvas, null);
                break;
            // OVL14.PAS:375-376: no script runs.
            case 4:
                Party.ToggleSearch();
                Redraw(canvas, null);
                break;
            case 5:
                Command(canvas, () => Turn(Party.Look), look: true);
                break;
            default:
                Redraw(canvas, null);
                break;
        }
    }

    // A word of the menu shown, numbered as in the 3D menu.
    private byte Word(byte chosen) => (byte)(LandPage is null ? chosen : chosen + 1);

    private static IEnumerable<ScriptEvent> Turn(Action act)
    {
        act();
        yield break;
    }

    // DECIDED (user, 2026-12-30): OVL29.PAS:77-114, DrawWallMap, draws a door as a plain wall. The port marks it, as in CoK.
    // A wall the party can walk through stays a wall until it has walked through it. A door to another area is magenta.
    private AreaMapSide Door(byte mapId, int x, int y, MapFacing side)
    {
        var type = map.WallType(x, y, side);
        if (type == 0 || map.BarrierType(x, y, side) == 0)
        {
            return AreaMapSide.Plain;
        }
        var exit = PoolAreaExits.Contains(mapId, x, y, side);
        if (!PoolSecretWalls.Contains(mapId, x, y, side, type))
        {
            return exit ? AreaMapSide.Exit : AreaMapSide.Door;
        }
        if (!explored.IsDoorRevealed(mapId, x, y, side))
        {
            return AreaMapSide.Plain;
        }
        return exit ? AreaMapSide.SecretExit : AreaMapSide.SecretDoor;
    }

    // A step forward; walking through a secret door reveals both its sides.
    private StepResult Step()
    {
        var (fromX, fromY, facing) = (Party.Column, Party.Row, (MapFacing)Party.Facing);
        var mapId = (byte)(scripts?.Memory[MapBlockAddress] ?? 0);
        var result = Party.Forward();
        if (result == StepResult.Moved)
        {
            Reveal(fromX, fromY, facing);
            Reveal(Party.Column, Party.Row, (MapFacing)(((int)facing + 4) % 8));
        }
        return result;

        void Reveal(int x, int y, MapFacing side)
        {
            if (PoolSecretWalls.Contains(mapId, x, y, side, map.WallType(x, y, side)))
            {
                explored.RevealDoor(mapId, x, y, side);
            }
        }
    }

    // OVL14.PAS, DoWildernessMenu: a step, or the choices before a locked door.
    private IEnumerable<ScriptEvent> StepForward()
    {
        if (MoveCancelled())
        {
            yield break;
        }
        var result = Step();
        if (result != StepResult.Locked)
        {
            // OVL14.PAS:278 and 554-557: a step, or a way that does not open.
            Sound?.Invoke(result == StepResult.Moved ? PoolSounds.Step : PoolSounds.NoAction);
            yield break;
        }
        var members = party.OfType<PoolCharacter>().ToList();
        if (Party.DoorMenu(members) is not { } options)
        {
            Sound?.Invoke(PoolSounds.NoAction);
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
            Step();
            Sound?.Invoke(PoolSounds.Step);
        }
        else
        {
            Sound?.Invoke(PoolSounds.NoAction);
        }
    }

    // The command, inside the area's step and search entries when there is a script.
    private void Command(
        IndexedCanvas canvas, Func<IEnumerable<ScriptEvent>> command, bool stepping = false, bool look = false)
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
        if (scripts is not null)
        {
            // OVL14.PAS:ClampPartyPosition (235-270): set for a step that would leave the map, before the step entry.
            scripts.Memory[MapEdgeAddress] = (ushort)(stepping && Party.StepLeavesMap ? 1 : 0);
            // OVL14.PAS:350.
            scripts.Memory[PoolScriptMachine.MoveCancelAddress] = 0;
            // OVL03.PAS:2370-2371.
            scripts.Memory[PreviousColumnAddress] = (ushort)Party.Column;
            scripts.Memory[PreviousRowAddress] = (ushort)Party.Row;
        }
        player.TextDelay = gameSpeed();
        player.Start(canvas, scripts is null ? Act() : CommandScripts(scripts, canvas, Act, look));
        FinishScript(canvas);
    }

    /// <summary>Time passes: a message gives the line back to the menu, and a script's pause runs out.</summary>
    public void Advance(IndexedCanvas canvas, double elapsedMilliseconds)
    {
        if (battle is not null)
        {
            battle.Advance(canvas, elapsedMilliseconds);
            if (battle.ViewRequest is { } viewed && !ViewRequested)
            {
                if (scripts?.Memory.Party is { } scripted)
                {
                    scripted.Selected = scripted.Members.ToList().IndexOf(viewed);
                }
                ViewRequested = true;
            }
            return;
        }
        if (animation is not null)
        {
            if (AdvanceAnimation(canvas, elapsedMilliseconds))
            {
                // OVL18.PAS:105-106: after the ending the screen is drawn again; the script goes on.
                Redraw(canvas, null);
                CanvasText.ClearRect(canvas, 0, 24, 39, 24);
                player.Release(canvas);
                FinishScript(canvas);
            }
            return;
        }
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

    // True when the animation has just finished.
    private bool AdvanceAnimation(IndexedCanvas canvas, double elapsedMilliseconds)
    {
        animationLeft -= elapsedMilliseconds;
        while (animationLeft <= 0)
        {
            if (!animation!.MoveNext())
            {
                animation.Dispose();
                animation = null;
                return true;
            }
            animationLeft += animation.Current;
        }
        return false;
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
        PoolScriptMachine machine, IndexedCanvas canvas, Func<IEnumerable<ScriptEvent>> command, bool look)
    {
        machine.BeginCommand();
        // OVL14.PAS:377-383 and OVL03.PAS:2355-2365: Look runs the search entry only, as a searching party.
        if (!look)
        {
            foreach (var item in Entry(machine, PoolScriptEntry.Step))
            {
                yield return item;
            }
        }
        if (!machine.BlockStarted && !machine.PartyDestroyed)
        {
            foreach (var item in command())
            {
                yield return item;
            }
            looking = look;
            foreach (var item in Entry(machine, PoolScriptEntry.Search))
            {
                yield return item;
            }
            looking = false;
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
    private IEnumerable<ScriptEvent> AreaStep(PoolScriptMachine machine, IndexedCanvas canvas)
    {
        do
        {
            var selected = Selected;
            // OVL03.PAS, RunAreaStep: VarMapEdgeHit is cleared, or the new area takes the step that left the last one for
            // its own and sends the party on again.
            machine.Memory[MapEdgeAddress] = 0;
            foreach (var item in Entry(machine, PoolScriptEntry.Initial))
            {
                yield return item;
            }
            DrawViewWindow(canvas);
            DrawLocation(canvas);
            if (machine.LandPage is { } page && LandMap.RiverClears(page, address => machine.Memory[address]))
            {
                yield return new RiverClearsEvent();
            }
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
    // The other words the engine writes are set where their commands run (compared with all its writes, 2026-12-29).
    // Unimplemented: the speed and picture settings at $49FC and $49FF, which the engine writes only as it saves.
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
        memory[0x6DCA] = (ushort)(Party.Searching || looking ? 1 : 0);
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
            // Without the items a fight cannot be set up, and the script just stops.
            case BattleEvent fight when items is not null:
                battle = new PoolBattleScreen(graphics, text)
                {
                    SpeedChanged = SpeedChanged,
                    Sound = BattleSound,
                    DeveloperUnlocked = DeveloperUnlocked,
                    NoCasting = scripts is not null && scripts.Memory[NoCastingAddress] > 0,
                };
                battle.Show(canvas, fight, BattleGround(), (MapFacing)Party.Facing, items, random, gameSpeed());
                fighting = fight;
                player.Hold();
                break;
            case TreasureFoundEvent found:
                TreasureRequested = true;
                BattleResult = found.Battle;
                player.Hold();
                break;
            // The shared screen for a destroyed party draws its words in this frame.
            // PORT DEFECT: OVL03.PAS:1857-1866 titles the window 'The END!' and ends on 'press <enter>/<return> to
            // continue'; the shared screen has no title and its own prompt. A lost battle shows the same screen (OVL05.PAS,
            // EndBattle), whose sentence starts with a capital there.
            case PartyDestroyedEvent:
                PoolOfRadianceFrame.Window(canvas, graphics, 1, 1, 38, 22);
                break;
            // OVL03.PAS:ClearPictureWindowCommand (1917-1928): columns and rows 1 to 15.
            case ClearPictureEvent:
                CanvasText.ClearRect(canvas, 1, 1, 15, 15);
                closeUp = 255;
                pictureCleared = true;
                break;
            case GlyphRunEvent run:
                DrawGlyphs(canvas, run);
                break;
            case PartyChangedEvent:
                roster.DisplayParty(canvas, party, Selected, InterfaceState.View3D, false);
                break;
            case TrainingHallEvent hall:
                TrainingRequested = hall.Classes;
                player.Hold();
                break;
            case EndingEvent final:
                CanvasText.ClearRect(canvas, 0, 24, 39, 24);
                animation = PoolEnding.Play(canvas, graphics, text, final.TileSet, final.PartySize, gameSpeed()).GetEnumerator();
                animationLeft = 0;
                player.Hold();
                AdvanceAnimation(canvas, 0);
                break;
            case RiverClearsEvent:
                CanvasText.ClearRect(canvas, 0, 24, 39, 24);
                animation = ClearRiver(canvas).GetEnumerator();
                animationLeft = 0;
                player.Hold();
                AdvanceAnimation(canvas, 0);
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
                // OVL07.PAS:280-295: on the map the sprite is always its second, and there is no close-up.
                var distance = LandPage is null ? monster.Distance : 1;
                if (graphics.Sprite(TileSet, monster.SpriteId) is var frames && distance < frames.Count)
                {
                    DungeonViewRenderer.DrawSprite(canvas, frames[distance]);
                }
                if (monster.Distance == 0 && LandPage is null)
                {
                    ShowCloseUp(canvas, monster.PictureId);
                }
                else if (LandPage is null)
                {
                    // PORT DEFECT: OVL07.PAS:264-311, ShowEncounterPicture, does not wait; in the original the loading of the
                    // next picture leaves this one up before an approach (OVL03.PAS:546-557). The port holds it for a moment.
                    player.Pause(gameSpeed() * 100);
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
        PoolOfRadianceFrame.Window(canvas, graphics, 1, 1, 15, 15);
        if (LandPage is null)
        {
            PoolOfRadianceFrame.Window(canvas, graphics, 3, 3, 13, 13);
        }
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
        if (PartyLost)
        {
            return;
        }
        player.BottomClear = true;
        // OVL03.PAS:EndCommand (240-245): the picture window's frames again.
        // A script can move the party on the map, which the window then shows (OVL03.PAS:2240-2245).
        if (pictureCleared || LandPage is not null)
        {
            pictureCleared = false;
            DrawViewWindow(canvas);
        }
        roster.DisplayParty(canvas, party, Selected, InterfaceState.View3D, false);
        DrawLocation(canvas);
        OpenMenu(canvas);
        if (scriptFailed)
        {
            scriptFailed = false;
            ShowMessage(canvas, "Not ported yet.");
        }
        else if (commandMessage is not null)
        {
            ShowMessage(canvas, commandMessage);
        }
        commandMessage = null;
    }

    // The view, party list, location and menu again; the text window is left as it is.
    private void Redraw(IndexedCanvas canvas, string? message)
    {
        DrawViewWindow(canvas);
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
        // Six words, ordinals 0 to 5, or five on the map of the land.
        menu.Menu.EnableChoices((byte)(LandPage is null ? 5 : 4));
        menu.Open(canvas, "", LandPage is null ? Commands : LandCommands);
    }

    // RES09.PAS:DrawWindow: the inside is cleared and the frame drawn one cell outside it, from symbol $114.
    private void DrawView(IndexedCanvas canvas)
    {
        if (LandPage is { } page)
        {
            DrawLandMap(canvas, page);
            return;
        }
        var mapId = (byte)(scripts?.Memory[MapBlockAddress] ?? 0);
        explored.Mark(mapId, Party.Column, Party.Row);
        byte WallType(int x, int y, MapFacing side) => map.WallType(x, y, side);
        if (AreaMapShown)
        {
            DungeonViewRenderer.DrawAreaMap(canvas, graphics, AreaMap, WallType, Party.Column, Party.Row,
                (MapFacing)Party.Facing, (x, y) => explored.Contains(mapId, x, y), (x, y, side) => Door(mapId, x, y, side));
            return;
        }
        // OVL29.PAS:DrawWallDescriptors: the ceiling or sky, a line, two gray lines and the floor.
        // PORT DEFECT: OVL26.PAS:94-136 gives the line, the gray lines and the floor their colors from the view codes
        // ($0F, 7 and 6 by default; a script write to $C059 or $C05F changes them); here the line is black and they are fixed.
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

    // OVL26.PAS:ShowAreaView (150-163) and DrawPartyMarker: five by five tiles of 24x24 from cell (1, 1), and the
    // marker, whose six pictures go on by one each time the map is drawn.
    // OVL10.PAS:645: a fight is on the dungeon map in a 3D area, else on the square of the land.
    private PoolBattleGround BattleGround()
    {
        if (LandPage is not { } page)
        {
            return new(map, Party.Column, Party.Row);
        }
        var memory = scripts!.Memory;
        return new(null,
            LandBlock: LandMap.Block(page, memory[LandMap.ColumnAddress], memory[LandMap.RowAddress]),
            RuinsGone: LandMap.RuinsGone(address => memory[address]));
    }

    private void DrawLandMap(IndexedCanvas canvas, int page)
    {
        const int Tile = 24, Origin = 8;
        var memory = scripts!.Memory;
        int column = memory[LandMap.ColumnAddress], row = memory[LandMap.RowAddress];
        var (left, top) = LandMap.Window(page, column, row);
        var clean = riverCleared || LandMap.RiverIsClean(address => memory[address]);
        DrawLandTiles(canvas, left, top, tile => clean
            ? [.. graphics.LandTile(tile.SecondBank, tile.Index).Select(color => LandMap.CleanColor(tile, color))]
            : graphics.LandTile(tile.SecondBank, tile.Index));
        var (markX, markY) = LandMap.Marker(page, column, row);
        canvas.Draw(graphics.LandMarker(markerFrame, mirrored: Party.Facing > 3), Tile, Tile,
            Origin + (markX * Tile), Origin + (markY * Tile), transparent: 255);
        markerFrame = (markerFrame + 1) % MarkerFrames;
    }

    private void DrawLandTiles(IndexedCanvas canvas, int left, int top, Func<LandTile, byte[]> pixels)
    {
        const int Tile = 24, Origin = 8;
        for (var y = 0; y < LandMap.WindowSize; y++)
        {
            for (var x = 0; x < LandMap.WindowSize; x++)
            {
                var tile = LandMap.Tile(left + x, top + y, address => scripts!.Memory[address]);
                canvas.Draw(pixels(tile), Tile, Tile, Origin + (x * Tile), Origin + (y * Tile));
            }
        }
    }

    // OVL18.PAS:113-158, AnimateAreaDoors: more of the river's pixels change at each of nine views of it, then all.
    // PORT DEFECT: the source changes pixels at random with no pause between the views, so how fast it runs and how many
    // pixels each view changes depend on the machine and the adapter; the port changes one in four of those left and
    // waits 100 milliseconds.
    private IEnumerable<double> ClearRiver(IndexedCanvas canvas)
    {
        var tiles = new Dictionary<LandTile, byte[]>();
        byte[] Pixels(LandTile tile)
        {
            if (!tiles.TryGetValue(tile, out var pixels))
            {
                tiles[tile] = pixels = [.. graphics.LandTile(tile.SecondBank, tile.Index)];
            }
            return pixels;
        }

        DrawLandTiles(canvas, RiverViews[0].Column, RiverViews[0].Row, Pixels);
        foreach (var (column, row) in RiverViews)
        {
            foreach (var (tile, pixels) in tiles)
            {
                for (var at = 0; at < pixels.Length; at++)
                {
                    if (random.Next(0, 3) == 0)
                    {
                        pixels[at] = LandMap.CleanColor(tile, pixels[at]);
                    }
                }
            }
            DrawLandTiles(canvas, column, row, Pixels);
            yield return 100;
        }
        riverCleared = true;
        DrawLandTiles(canvas, 23, 25, tile =>
            [.. graphics.LandTile(tile.SecondBank, tile.Index).Select(color => LandMap.CleanColor(tile, color))]);
        // DECIDED (user, 2026-12-29): paced as in DKK; OVL18.PAS:154-155 waits twice DelayByGameSpeed's 225 milliseconds
        // a step.
        yield return 2 * gameSpeed() * 100;
    }

    // RES12.PAS:DrawPartyRoster.
    public void DrawLocation(IndexedCanvas canvas)
    {
        var clock = Party.Clock;
        var (column, row, hidden) = (Party.Column, Party.Row, false);
        // RES12.PAS:1638-1662: on the map, the square of the whole grid.
        if (LandPage is { } page)
        {
            var memory = scripts!.Memory;
            (column, row, hidden) = (LandMap.PageColumn(page) + memory[LandMap.ColumnAddress], memory[LandMap.RowAddress],
                !LandMap.ShowsPosition(address => memory[address]));
        }
        LocationLine.Draw(canvas, text, LocationLine.Format(
            column, row, Party.Facing, clock[GameClockUnit.Hour],
            (clock[GameClockUnit.TenMinutes] * 10) + clock[GameClockUnit.Minute], positionHidden: hidden,
            searching: Party.Searching));
    }
}

/// <summary>The screen's own event: the river is to be seen clearing (OVL03.PAS:2270-2271).</summary>
internal sealed record RiverClearsEvent : ScriptEvent;
