using ModernGoldBox.Formats;
using ModernGoldBox.Core.Exploration;
using ModernGoldBox.Scripting;
using HorizontalMenu = ModernGoldBox.Presentation.Menus.HorizontalMenu;
using VerticalMenuView = ModernGoldBox.Presentation.Menus.VerticalMenuView;
using VerticalMenuResult = ModernGoldBox.Presentation.Menus.VerticalMenuResult;
using VerticalMenuRow = ModernGoldBox.Presentation.Menus.VerticalMenuRow;
using HorizontalMenuView = ModernGoldBox.Presentation.Menus.HorizontalMenuView;
using MenuClickContext = ModernGoldBox.Presentation.Menus.MenuClickContext;
using Krynn.Presentation;
using Krynn.Core.Scripting;
using ChampionsOfKrynn.Formats.World;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Exploration;
using ChampionsOfKrynn.Core.Game;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Formats.Maps;
using ChampionsOfKrynn.Formats.Presentation;
using ChampionsOfKrynn.Formats.Scripting;
using ModernGoldBox.Core;
using ModernGoldBox.Presentation;
using ChampionsOfKrynn.Core.Audio;
using ChampionsOfKrynn.Presentation.MainMenu;
using ChampionsOfKrynn.Presentation.Status;
using ChampionsOfKrynn.Presentation.Temple;

namespace ChampionsOfKrynn.Presentation.Exploration;

public sealed class ExplorationSession : IGbvmInterfaceWindow
{
    private readonly Party party;
    private readonly Queue<CreatureMessage> timeMessages = new();
    private CreatureMessage? lastTimeCreatureMessage;
    private readonly GameClock clock;
    private readonly ExplorationMoveCommandService movement;
    private readonly ExplorationSearchState search = new();
    // eclvm.pas:GameLoop, line 2113: GDVars.searchBackup, bit 0 of
    // searchFlags while a Look's searchLocation run is in progress.
    private ushort? lookSearchBackup;
    private readonly ExplorationLoopCoordinator coordinator;
    private readonly EclScriptCoordinator scripts;
    private readonly EclEncounterState encounter = new();
    private readonly EclEncounterEventHandler encounterHandler;
    // The overland cursor while GDVars.interfaceState is OVERLAND, or
    // null in VIEW_3D. A script write that changes VIEW_3D replaces it
    // (eclmenu.pas:WriteGbvm, lines 655-662; View3DChanged).
    private OverlandMovementState? overland;
    private readonly EclPartyEventHandler partyHandler;
    private EclScript? sceneScript;
    private byte movementLock;
    // GDVars.doorOpen[0..2]: whether Bash, Pick and Knock may still be
    // offered at the barrier ahead. gameinit.pas, lines 140 and 251 fill
    // it with 1; explore.pas:MovePartyForward3D (line 275) does again
    // after each 3D step.
    private readonly bool[] doorOpen = [true, true, true];
    private MovementDisposition lastDisposition =
        MovementDisposition.Move;
    private EclInteractionRequiredException? pendingInteraction;
    private EclInteractionRequiredException? horizontalMenuSource;
    // EclHMenu builds the '~' menu in a String[50] (eclvm.pas:656), and MenuHorizontal takes the prepared menu as a TStr40.
    private const int MaximumMenuLength = 50;
    private const int MaximumShownMenuLength = 40;

    // The script menus draw as they go; the host draws them where the player sees them, so these copies need no font.
    private readonly IndexedCanvas menuScratch = new(320, 200);
    private readonly CanvasText menuBlank = new(new byte[CanvasText.GlyphCount * CanvasText.CellSize]);
    private ScriptMenuSelect? horizontalMenu;
    private ScriptMenuSelect? pickMenu;
    // The script's vertical list, and the line typed for INPUT STRING or INPUT NUMBER, each kept while its interaction waits.
    private VerticalMenuView? verticalMenu;
    private object? verticalMenuSource;
    private StringPrompt? stringPrompt;
    private NumberPrompt? numberPrompt;
    private object? promptSource;

    /// <summary>The game's font, which the script's vertical list is drawn with; without it the list draws blank cells.</summary>
    public CanvasText? MenuFont { get; set; }

    /// <summary>What <see cref="VerticalMenu"/> has drawn: its list and the bottom row.</summary>
    public IndexedCanvas VerticalMenuCanvas { get; } = new(320, 200);

    /// <summary>The first screen row of the vertical list, below the script's message.</summary>
    public int VerticalMenuFirstRow =>
        Math.Min(22, 17 + Math.Min(5, new TextWindowLayout().Wrap(InteractionTitle, 38).Count()));
    private readonly GameDisk disk;
    private byte monsterSpriteDisk;
    private string? horizontalMenuText;
    private string sceneText = string.Empty;
    // The encounter menu's message window: what it showed before this
    // pass's display, and a step message ("Both sides wait.") typed before
    // the pass clears it (eclvm.pas:EclEncounter, lines 1331 and 1309).
    private string? encounterWindowBase;
    private string? encounterNotice;
    private bool campEntryPending;
    private bool campEntryReady;
    // The camp-interrupted script is running, so eclvm.pas:EnterCamp's
    // epilogue (lines 1781-1784) waits for it to end (EndCamp).
    private bool campInterruptedRunning;
    // eclvm.pas:EnterCamp, line 1784: MapCurs.DrawCursor after camp, which
    // also draws the cursor over a big picture.
    private bool overlandCursorDrawnAfterCamp;
    private bool mainMenuEntryReady;
    private int newScriptEntryIndex;
    private bool newScriptTransitionActive;
    private int newScriptTransitionCount;
    private readonly WallSetDefinition?[] wallSets =
        new WallSetDefinition?[3];
    private readonly DaxPicture?[] wallSymbols =
        new DaxPicture?[3];
    private readonly Func<byte, DaxPicture>? symbolLoader;
    private readonly Func<byte, DaxPicture>? pictureLoader;
    private readonly Func<byte, DaxSpriteAnimation>? spriteLoader;
    private readonly Func<byte, DaxPicture>? headLoader;
    private readonly Func<byte, DaxPicture>? bodyLoader;
    private readonly EclPortraitSlots portraits = new();
    private byte? monsterSpriteId;
    private DaxSpriteAnimation? monsterSprite;
    private readonly Action<ushort>? soundCommand;
    private readonly GbvmMemory worldMemory;
    private readonly KrynnWorldState? worldState;
    // eclvm.pas:GameLoop, lines 2126-2142 still to run for a forward or
    // overland step whose vmRun paused for input.
    private bool gameLoopStepPending;
    // explore.pas:ResolveMovement's branch (lines 479, 527): the
    // interface whose menu ended with the step.
    private bool overlandStep;
    // eclvm.pas:GameLoop, line 2128: newEclFlag after the step's vmRun.
    private bool stepNewEcl;
    // eclvm.pas:GameLoop, line 2064: GDVars.enteringLoop.
    private bool enteringLoop;
    // GDVars.filesLoaded, mapLoaded and piecesLoaded: set by
    // eclvm.pas:EclLoadFiles (lines 502, 505, 512) and cleared at GameLoop
    // entry (lines 2060-2063).
    private bool filesLoaded;
    private bool mapLoaded;
    private bool piecesLoaded;
    // eclvm.pas:GameLoop, lines 2093-2101 still to run after the initial
    // entry (and anything it paused for) has ended.
    private bool loopEntryPending;

    /// <summary>The world's robe moon phases (charhlp.pas:1501-1508), or null before a world is loaded.</summary>
    public Krynn.Core.Moons.IRobeMoonSource? RobeMoon => worldState;

    public byte CombatGameDelay =>
        worldState?.GameDelay ?? 0;

    /// <summary>
    /// The first message an effect handler printed while game time passed
    /// (charhlp.pas:973-994 PrintCreatureMessage, outside combat), or null.
    /// Shown for <see cref="TimeMessagePauseSeconds"/>, then
    /// <see cref="AdvanceTimeMessage"/> moves to the next.
    /// </summary>
    // PORT DEFECT: the source prints each message while the move, Look or
    // ECL CLOCK (eclvm.pas:1590-1599) is running. Here they are queued and
    // shown once that command returns, before any ECL input it stopped on.
    // A Sound entry keeps the window of the creature message before it
    // (CreatureDowned plays and pauses with the kill message still shown,
    // fxengine.pas:247, 256-259); a bottom line shows no window.
    public TempleMessageWindow? TimeMessageWindow
    {
        get
        {
            if (!timeMessages.TryPeek(out var message) ||
                message.Kind is
                    CreatureMessageKind.BottomLine or
                    CreatureMessageKind.Prompt)
            {
                return null;
            }

            var shown = message.Kind == CreatureMessageKind.Sound
                ? lastTimeCreatureMessage
                : message;
            if (shown is null)
            {
                return null;
            }
            var member = party.Members.FirstOrDefault(
                character => character.Identity.Id == shown.Character);
            return new(
                member?.Identity.Name ?? string.Empty,
                shown.InPlay,
                shown.Text,
                member is not null &&
                    CharacterTrainingService.IsReadyToTrain(member));
        }
    }

    /// <summary>
    /// The bottom-line text an effect handler printed while game time
    /// passed (charhlp.pas:965-971 PrintBottomLine: row 24, light green,
    /// for one PauseOnly), or null.
    /// </summary>
    public string? TimeBottomLine =>
        timeMessages.TryPeek(out var message) &&
        message.Kind == CreatureMessageKind.BottomLine
            ? message.Text
            : null;

    /// <summary>
    /// The row-24 text of a TextRend.PrintAndPause (textrend.pas:506-512)
    /// waiting for its PauseOnly, with its colours, or null.
    /// </summary>
    public CreatureMessage? TimePrompt =>
        timeMessages.TryPeek(out var message) &&
        message.Kind == CreatureMessageKind.Prompt
            ? message
            : null;

    /// <summary>
    /// Stands in for the source's developer password,
    /// <c>ParamStr(2) = cmpStr</c> (modeinit.pas:10): the host's
    /// <c>--developer</c> switch. Today only Area reads it
    /// (explore.pas:340).
    /// </summary>
    public bool DeveloperUnlocked { get; set; }

    /// <summary>
    /// The sound command to play as the current time message starts
    /// (CbtMap.CreatureDowned outside combat, cbtmap.pas:529-531), or null.
    /// </summary>
    public ushort? TimeMessageSound =>
        timeMessages.TryPeek(out var message) &&
        message.Kind == CreatureMessageKind.Sound
            ? message.Sound
            : null;

    /// <summary>
    /// True while a time message, bottom line or sound pause is pending.
    /// </summary>
    public bool HasTimeMessage => timeMessages.Count > 0;

    /// <summary>textrend.pas:514-517 PauseOnly: game delay x 100 ms.</summary>
    public double TimeMessagePauseSeconds => CombatGameDelay * 0.1;

    public void AdvanceTimeMessage()
    {
        if (timeMessages.TryDequeue(out var message) &&
            message.Kind == CreatureMessageKind.Creature)
        {
            lastTimeCreatureMessage = message;
        }
        if (timeMessages.Count == 0)
        {
            lastTimeCreatureMessage = null;
        }
    }

    public (int First, int Second, int Third) TopJunctions =>
        worldState?.TopJunctions ?? (0, 0, 0);

    /// <summary>
    /// gametime.pas:174 ClockDisplay when the hours carry into a day: the top-border
    /// ornaments step on (the zone words camp time also steps).
    /// </summary>
    public (int First, int Second, int Third) AdvanceTopJunctions()
    {
        worldState?.AdvanceTopJunctions();
        return TopJunctions;
    }

    public ushort CombatMorale =>
        worldState?.EncounterMorale ?? 0;

    public byte CombatMovementModifier =>
        worldState?.PartyMovementModifier ?? 0;

    public ZoneThac0Modifiers CombatThac0Modifiers =>
        worldState?.ZoneThac0 ?? default;

    public bool CombatReviveZone =>
        worldMemory.ReadWord(KrynnZone1Registers.ReviveFlag) != 0;
    public bool CombatDuel => encounter.Duel;
    /// <summary>c_gbvm.pas:ANTI_MAGIC ($4BE5) in zone 0.</summary>
    public bool CombatAntiMagic =>
        worldMemory.ReadWord(KrynnZone0Registers.AntiMagic) != 0;
    public bool CombatWithholdsExperience =>
        worldMemory.ReadWord(KrynnZone0Registers.MirrorDuel) != 0;
    public bool CombatSuppressesLootItems =>
        worldMemory.ReadWord(
            KrynnZone1Registers.NoCombatItems) == 1;
    public PostCombatLoot? ConsumeCombatTreasure() =>
        partyHandler.ConsumeTreasure() is { } treasure
            ? new(treasure.Money, treasure.Items)
            : null;

    /// <summary>
    /// True when the pending COMBAT runs a shop rather than a fight
    /// (eclvm.pas:EclCombat, lines 920-921).
    /// </summary>
    public bool ShopRequested =>
        pendingInteraction is { EclEvent.Kind: EclEventKind.Combat } &&
        EclCombatRouter.Route(encounter, worldMemory) ==
            EclCombatRoute.Shop;

    /// <summary>
    /// True when the pending COMBAT runs a temple rather than a fight
    /// (eclvm.pas:EclCombat, lines 920 and 937).
    /// </summary>
    public bool TempleRequested =>
        pendingInteraction is { EclEvent.Kind: EclEventKind.Combat } &&
        EclCombatRouter.Route(encounter, worldMemory) ==
            EclCombatRoute.Temple;

    /// <summary>
    /// True when the pending COMBAT has no monsters, duel, shop or temple,
    /// so it runs only the post-combat treasure and summary
    /// (eclvm.pas:EclCombat, lines 920 and 954-966). The vault's withdrawal
    /// pays out this way.
    /// </summary>
    public bool PostCombatOnlyRequested =>
        pendingInteraction is { EclEvent.Kind: EclEventKind.Combat } &&
        EclCombatRouter.Route(encounter, worldMemory) ==
            EclCombatRoute.PostCombat;

    /// <summary>
    /// Starts the shop the pending COMBAT asks for: clears the zone's shop
    /// request and returns the goods, the pending treasure items, with the
    /// zone's price level. The goods stay in the treasure, as the source
    /// shop does not free them (shop.pas:ShopMainMenu).
    /// </summary>
    public (IReadOnlyList<Item> Stock, ushort PriceLevel) BeginShop()
    {
        if (!ShopRequested || pendingInteraction is null)
        {
            throw new InvalidOperationException(
                "No ECL shop is pending.");
        }

        var priceLevel = encounterHandler.BeginShop(
            pendingInteraction.Session);
        return (partyHandler.Treasure?.Items ?? [], priceLevel);
    }

    /// <summary>
    /// Starts the temple the pending COMBAT asks for: clears the zone's
    /// temple request (eclvm.pas:EclCombat, line 939).
    /// </summary>
    public void BeginTemple()
    {
        if (!TempleRequested || pendingInteraction is null)
        {
            throw new InvalidOperationException(
                "No ECL temple is pending.");
        }

        encounterHandler.BeginTemple(pendingInteraction.Session);
    }

    /// <summary>
    /// Leaves the shop and resumes the script after COMBAT. The shop's
    /// money pool stays in the treasure money; no post-combat settlement
    /// runs (eclvm.pas:EclCombat, lines 921-936 and 995-1000).
    /// </summary>
    public bool CompleteShop(Money pool) =>
        CompleteService(pool, "Shop closed.");

    /// <summary>
    /// Leaves the temple and resumes the script after COMBAT, as
    /// <see cref="CompleteShop"/>: the pool left in the temple stays in the
    /// treasure money (temple.pas:TempleMainMenu, line 427, clears it on
    /// entry and nothing clears it on exit; eclvm.pas:EclCombat, lines
    /// 937-952 and 995-1000).
    /// </summary>
    public bool CompleteTemple(Money pool) =>
        CompleteService(pool, "Temple closed.");

    private bool CompleteService(Money pool, string closedStatus)
    {
        ArgumentNullException.ThrowIfNull(pool);
        if (pendingInteraction is null ||
            pendingInteraction.EclEvent.Kind != EclEventKind.Combat)
        {
            return false;
        }

        var interaction = pendingInteraction;
        pendingInteraction = null;
        BeginEclRun();
        var messages = new List<string>();
        try
        {
            partyHandler.SetTreasureMoney(pool, interaction.Session);
            encounterHandler.CompleteService(interaction.Session);
            // eclvm.pas:EclCombat, lines 925-929, 944-948 and 1001-1002:
            // after a shop or temple the noncombat interface is redrawn,
            // except overland (redraw := False).
            DisplayNoncombatInterface();
            scripts.Resume(
                interaction.Session,
                interaction.EclEvent,
                new EclEventResponse(ServiceCompleted: true));
            ApplyEclResults(messages);
            RunNewScriptTransitions(messages);
            SceneCompleted = true;
        }
        catch (EclInteractionRequiredException next)
        {
            SceneCompleted = false;
            EnterInteraction(next, messages);
            return true;
        }
        catch (Exception exception) when (IsEclFailure(exception))
        {
            Status = exception.Message;
            SceneText = string.Join(" ", messages);
            EndCampAfterInterruptedRun();
            return false;
        }

        SceneText = string.Join(" ", messages);
        Status = closedStatus;
        ResetInteractionInput();
        EndCampAfterInterruptedRun();
        return true;
    }

    // The world's zones are the scripts' memory (see the constructor), so a
    // write through the world state is also seen at the GBVM address. Only
    // a session with no world state writes the GBVM word itself.
    public void SetCombatGameDelay(byte value)
    {
        if (worldState is not null)
        {
            worldState.SetGameDelay(value);
            return;
        }
        worldMemory.WriteWord(KrynnZone0Registers.GameDelay, value);
    }

    public void SetCombatAttackedAlly(bool value)
    {
        if (worldState is not null)
        {
            worldState.SetAttackedAlly(value);
            return;
        }
        worldMemory.WriteWord(
            KrynnZone1Registers.AttackedAlly,
            value ? (ushort)1 : (ushort)0);
    }

    private readonly ExploredCells explored;
    private bool enteringInteraction;

    public ExplorationSession(
        Party party,
        GameClock clock,
        GeoMap map,
        int startX,
        int startY,
        MapFacing facing,
        IRandom random,
        EclScript? sceneScript = null,
        Func<byte, GeoMap>? mapLoader = null,
        Func<byte, DaxPicture>? pictureLoader = null,
        Func<byte, EclScript>? scriptLoader = null,
        Func<byte, WallSetDefinition>? wallSetLoader = null,
        Func<byte, DaxPicture>? symbolLoader = null,
        IEclCreatureCatalog? creatureCatalog = null,
        Action<ushort>? soundCommand = null,
        KrynnWorldState? worldState = null,
        BaseItemCatalog? itemCatalog = null,
        Func<byte, IReadOnlyList<Item>>?
            fixedTreasureLoader = null,
        IGameTime? gameTime = null,
        Func<byte, DaxSpriteAnimation>? spriteLoader = null,
        Func<byte, DaxPicture>? headLoader = null,
        Func<byte, DaxPicture>? bodyLoader = null,
        GameDisk? gameDisk = null)
    {
        disk = gameDisk ?? new();
        // Before anything is loaded (saveload.pas:700).
        disk.Restore(worldState?.CurrentDisk ?? 1);
        this.spriteLoader = spriteLoader;
        this.headLoader = headLoader;
        this.bodyLoader = bodyLoader;
        this.party = party ??
            throw new ArgumentNullException(nameof(party));
        this.clock = clock ??
            throw new ArgumentNullException(nameof(clock));
        gameTime = gameTime is null
            ? null
            : new CreatureMessageRecordingGameTime(gameTime, timeMessages);
        this.symbolLoader = symbolLoader;
        this.pictureLoader = pictureLoader;
        this.soundCommand = soundCommand;
        this.worldState = worldState;
        // The scripts read and write the world's own zones, as the
        // original does; a private copy would overwrite what the camp
        // changes (clock ornaments, game speed, difficulty) on the next
        // write-back.
        worldMemory = worldState is null
            ? new()
            : new(
                worldState.Zone0Storage,
                worldState.Zone1Storage,
                worldState.Zone2Storage);
        worldMemory.Disk = disk;
        // The overland cursor is zone0^.partyX/partyY, which the scripts
        // write too (mapcurs.pas:29-41; explore.pas:294-302).
        if (worldState is { IsRestored: true, View3D: false })
        {
            overland = new(
                new GbvmOverlandPosition(worldMemory),
                (OverlandFacing)worldState.Facing);
        }
        // GDVars.previousLocationType outlives GameLoop: gameinit.pas:191
        // starts it at MAIN_MENU, a load sets it to the saved interface
        // (saveload.pas:711; LegacyGameSaveReader), and the world state
        // keeps it while the main menu is up.
        PreviousLocationType = worldState is null
            ? InterfaceState.MainMenu
            : (InterfaceState)worldState.PreviousLocationType;
        if (worldState is not null)
        {
            encounter.Restore(
                checked((byte)Math.Min(
                    worldState.EncounterDistance,
                    byte.MaxValue)),
                worldState.SurpriseMask);
            movementLock = worldState.MoveLocked;
            Searching =
                (worldState.SearchFlags & 1) != 0;
            // saveload.pas:702-706 reloads the wall sets only in the 3D
            // view. On the overland they can be another disk's than the
            // current one, whose archive does not have them.
            if (worldState.View3D)
            {
                RestoreWallSets(
                    worldState,
                    wallSetLoader);
            }
        }
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(random);
        Map = new(map, startX, startY, facing);
        explored = worldState?.ExploredCells ?? new();
        Map.Stepped += MarkStep;
        Map.OutsideIsEmpty = () => Ecl.CurrentEclId is 0 or 80;
        if (Searching)
        {
            search.ToggleSearch();
        }
        movement = new(
            Map,
            clock,
            search,
            overland,
            menuState,
            gameTime);
        LockedDoorMenu = new(horizontalChoice);
        MapMenu = new(
            menuState,
            horizontalChoice,
            () => party.Current is { } current &&
                ExplorationMenuPolicy.CanCast(current));
        // PORT DEFECT: eclvm.pas:GameLoop, line 2101 starts the map menu
        // with extendedMode 0 (the command menu). The session starts in
        // movement mode so that callers driving Execute and
        // ExecuteOverland directly (the tests) can step; a host that shows
        // the map menu calls MapMenu.ResetMovementMode at GameLoop entry,
        // as MonoGameExploration.Start does.
        if (overland is null)
        {
            movement.Enter3DMovementMode();
        }
        else
        {
            movement.EnterOverlandMovementMode();
        }
        var doors = new ExplorationDoorCommandService(
            new PickLockCommand(random),
            new BashDoorCommand(random),
            new KnockCommand(),
            Map);
        Ecl = new(
            mapLoader,
            pictureLoader,
            scriptLoader,
            wallSetLoader,
            // eclvm.pas:EclDelay (lines 1470-1475) and CALL $E804 (line
            // 1761) hold the screen in normal play too.
            pauseOnDelay: true,
            soundCommand: soundCommand);
        // eclvm.pas:GameLoop, lines 2066-2076: a new game starts in ECL
        // 36, a loaded one in the script it was saved in.
        Ecl.CurrentEclId = worldState?.PreviousEclId is > 0 and var saved
            ? saved
            : (byte)36;
        this.sceneScript = sceneScript;
        encounterHandler = new EclEncounterEventHandler(
            encounter,
            view3d: () => overland is null,
            Map,
            Ecl,
            party);
        // eclvm.pas:1726-1738: a map refresh that redraws the view clears
        // the monster flags (line 1728).
        Ecl.MonsterViewDirty = () =>
            encounterHandler.MonsterDisplay.EclGraphics ||
            encounterHandler.MonsterDisplay.SpriteShown;
        Ecl.MapRedrawn = () =>
            encounterHandler.MonsterDisplay.MapRedrawn();
        partyHandler = new(
            party,
            creatureCatalog,
            encounterHandler,
            random: random,
            damageCompleted: (eclEvent, session) =>
                throw new EclInteractionRequiredException(eclEvent, session),
            equipment: itemCatalog is null
                ? null
                : new EquipmentCommand(itemCatalog),
            recalculation: itemCatalog is null
                ? null
                : new EquipmentRecalculationService(itemCatalog),
            fixedTreasureLoader: fixedTreasureLoader,
            classStats: new CharacterDerivedStatCalculator(
                itemCatalog?.ToClassMasks()),
            moon: worldState);
        // eclvm.pas:1909-1912 and 1923-1926: the award's message waits for a key, as a print does.
        partyHandler.ExperienceAwarded = (text, session) =>
        {
            Ecl.ShowText(text);
            throw new EclInteractionRequiredException(new(EclEventKind.Print, Text: text, Clear: true), session);
        };
        worldMemory.CharacterWindow = partyHandler.CharacterWindow;
        // eclmenu.pas:ReadGbvm/WriteGbvm (lines 741-742, 754-778, 684-712):
        // the script's $C04B..$C04F registers are the party position.
        worldMemory.MapWindow = new ExplorationGbvmMapWindow(
            Map,
            () => overland);
        worldMemory.InterfaceWindow = this;
        Ecl.FilesLoaded = LoadedFiles;
        // eclvm.pas:EclPicture, line 367.
        encounterHandler.PictureViewRedrawAllowed = () =>
            InterfaceTransitionRules.PictureMayRedrawView(
                PreviousLocationType,
                InterfaceState);
        scripts = new EclScriptCoordinator(
            new EclVirtualMachine(random),
            clock,
            partyHandler,
            Map,
            gameTime,
            encounterHandler.ScriptStopped,
            partyHandler.ScriptExited);
        // eclvm.pas:GameLoop, line 2140 runs searchLocation after every
        // step (RunGameLoopStep), not only on a cell with an event.
        coordinator = new(
            doors,
            movement,
            scripts,
            worldMemory: worldMemory);
    }

    public ExplorationMapState Map { get; }
    public bool IsOverland => overland is not null;

    /// <summary>
    /// GDVars.interfaceState while the map is up: OVERLAND or VIEW_3D,
    /// switched by a script write to VIEW_3D (eclmenu.pas:655-662).
    /// </summary>
    public InterfaceState InterfaceState =>
        IsOverland ? InterfaceState.Overland : InterfaceState.View3D;

    /// <summary>
    /// GDVars.previousLocationType (gdvars.pas:206): the interface state
    /// before the last switch between the overland and the 3D view
    /// (eclmenu.pas:657).
    /// </summary>
    // Read by eclvm.pas:EclPicture (line 367, PictureViewRedrawAllowed),
    // EclLoadFiles (line 537, LoadedFiles) and NewEclDone (lines
    // 2034-2036, DisplayMapViewAfterNewEcl); NewEclDone sets it to the
    // interface state at its end (line 2049, CompleteNewScriptTransition).
    public InterfaceState PreviousLocationType { get; private set; }

    private void SetPreviousLocationType(InterfaceState value)
    {
        PreviousLocationType = value;
        if (worldState is not null)
        {
            worldState.PreviousLocationType = (byte)value;
        }
    }

    /// <summary>
    /// eclvm.pas:EclLoadFiles, lines 502-512 and 536-544: a LOAD FILES
    /// ($21, <paramref name="map"/>) or LOAD PIECES ($37) has run. Once
    /// both have run since GameLoop began and the interface before the
    /// last switch was the overland, a 3D view still entering the loop
    /// draws the view frame, the roster and the position line, and
    /// enteringLoop is cleared.
    /// </summary>
    // Unimplemented: CharHlp.DisplayParty (line 540) is presentation; the
    // host draws the roster from PartyPanelColumn every frame.
    private void LoadedFiles(bool map)
    {
        filesLoaded = true;
        if (map)
        {
            mapLoaded = true;
        }
        else
        {
            piecesLoaded = true;
        }
        var outcome = InterfaceTransitionRules.AfterLoadFiles(
            piecesLoaded,
            mapLoaded,
            PreviousLocationType,
            InterfaceState,
            enteringLoop);
        if (outcome == LoadFilesOutcome.None)
        {
            return;
        }
        if (outcome == LoadFilesOutcome.DrawsInterface)
        {
            // ApplyEclResults shows the frame after the run.
            Ecl.DrawViewFrame();
            PrintPositionAndTime();
        }
        enteringLoop = false;
    }

    /// <summary>
    /// eclmenu.pas:WriteGbvm, lines 655-662: a script changed the VIEW_3D
    /// word. previousLocationType takes the current interface state and
    /// the interface becomes the 3D view or the overland map.
    /// </summary>
    // PORT DEFECT: eclmenu.pas:657 stores whatever interfaceState holds;
    // the session knows only OVERLAND and VIEW_3D, so a switch while
    // another interface is up (MAIN_MENU before the first GameLoop pass,
    // gameinit.pas:191, or a shop) records the map's state instead.
    void IGbvmInterfaceWindow.View3DChanged(bool view3D)
    {
        SetPreviousLocationType(InterfaceState);
        if (view3D)
        {
            // The source's mapState.facing is shared by both views
            // (explore.pas:296-297), so the 3D view keeps the overland
            // facing.
            // PORT DEFECT: eclmenu.pas:655-662 leaves a diagonal overland
            // facing (NE, SE, SW, NW) in mapState.facing for the 3D view;
            // the 3D map holds only the four cardinal facings, so it keeps
            // its own facing then.
            if (overland is not null &&
                (byte)overland.Facing % 2 == 0)
            {
                Map.AssignFacing((MapFacing)overland.Facing);
            }
            overland = null;
        }
        else
        {
            overland ??= new(
                new GbvmOverlandPosition(worldMemory),
                (OverlandFacing)Map.Facing);
        }
        movement.Overland = overland;
        if (worldState is not null)
        {
            worldState.InterfaceState = (byte)InterfaceState;
        }
    }
    public int OverlandX => overland?.X ?? Map.X;
    public int OverlandY => overland?.Y ?? Map.Y;
    public OverlandFacing OverlandFacing =>
        overland?.Facing ?? (OverlandFacing)Map.Facing;

    public ExplorationEclEventHandler Ecl { get; }

    public Party Party => party;

    public EclEncounterState Encounter => encounter;

    public GameClock Clock => clock;

    public GbvmMemory WorldMemory => worldMemory;

    public bool AutomapVisible { get; private set; }

    public bool Searching { get; private set; }

    public string Status { get; private set; } =
        string.Empty;

    /// <summary>
    /// The message window's text. During ENCOUNTER MENU it is the window
    /// the menu shows (eclvm.pas:EclEncounter, lines 1276-1309).
    /// </summary>
    public string SceneText
    {
        get
        {
            // eclvm.pas:EclWho, line 1641: WHO clears rows 17-22 before it
            // asks.
            if (InteractionKind == EclEventKind.SelectCharacter)
            {
                return string.Empty;
            }
            if (ActiveEncounterMenu is not { } menu)
            {
                return DamagePages() is { PageCount: > 1 } pages
                    ? pages.CurrentPage
                    : Window;
            }
            return encounterNotice ??
                EclEncounterMessageWindow.Compose(
                    menu.Message,
                    encounterWindowBase ?? Window,
                    menu.View3D);
        }
        private set => sceneText = value;
    }

    /// <summary>
    /// True while a step message of the encounter menu is shown; the
    /// window moves on to the next pass's message once it has been typed
    /// (<see cref="ShowEncounterWindow"/>).
    /// </summary>
    public bool EncounterWindowPending => encounterNotice is not null;

    /// <summary>
    /// The encounter menu's next pass after a step message: the window
    /// shows this pass's message, or keeps the step message when there is
    /// none (eclvm.pas:EclEncounter, lines 1273-1309).
    /// </summary>
    public void ShowEncounterWindow()
    {
        if (encounterNotice is null)
        {
            return;
        }
        encounterWindowBase = encounterNotice;
        encounterNotice = null;
    }

    private EncounterMenuState? ActiveEncounterMenu =>
        pendingInteraction?.EclEvent.Kind == EclEventKind.EncounterMenu
            ? encounterHandler.ActiveMenu
            : null;

    /// <summary>
    /// The picture in the view box. Setting it, even to null, hides a
    /// shown portrait: a picture or a view redraw covers the whole box the
    /// portrait fills.
    /// </summary>
    public DaxPicture? ScenePicture
    {
        get => scenePicture;
        private set
        {
            scenePicture = value;
            PortraitShown = false;
        }
    }

    private DaxPicture? scenePicture;

    /// <summary>
    /// Whether a portrait is on screen (eclmenu.pas:DisplayPortrait,
    /// lines 370-377): <see cref="PortraitHead"/> at cell 3,3 and
    /// <see cref="PortraitBody"/> five rows below it
    /// (portrait.pas:DisplayPortraitBufs, lines 220-227), each opaque and
    /// either one missing drawn as nothing.
    /// </summary>
    public bool PortraitShown { get; private set; }

    /// <summary>
    /// A monster close-up is waiting behind the adjacent 3D sprite: the
    /// host shows the view without the picture, keeping the text already in
    /// the window, then calls <see cref="RevealCloseUp"/>.
    /// </summary>
    public bool CloseUpHeld { get; private set; }

    public void RevealCloseUp() => CloseUpHeld = false;

    /// <summary>The head the shown portrait was drawn with, or null.</summary>
    public DaxPicture? PortraitHead { get; private set; }

    /// <summary>The body the shown portrait was drawn with, or null.</summary>
    public DaxPicture? PortraitBody { get; private set; }

    /// <summary>The portrait slots (GDVars.portraits).</summary>
    public EclPortraitSlots Portraits => portraits;

    /// <summary>The PICTURE id of <see cref="ScenePicture"/>, or null.</summary>
    public byte? ScenePictureId
    {
        get => scenePictureId;
        private set
        {
            scenePictureId = value;
            // A big picture covers the whole map area, and with it a
            // cursor camp drew (eclvm.pas:EclPicture, lines 353-355).
            if (value >= ExplorationEclEventHandler.BigPictureFirstId)
            {
                overlandCursorDrawnAfterCamp = false;
            }
        }
    }

    private byte? scenePictureId;

    /// <summary>
    /// Set by the host: GDVars.recentlySaved := 0 in eclvm.pas:EnterCamp
    /// (line 1783), as the camp's epilogue runs (<see cref="EndCamp"/>).
    /// The flag is the game's (CampSession.RecentlySaved), which this
    /// session does not hold.
    /// </summary>
    public Action? ClearRecentlySaved { get; set; }

    /// <summary>
    /// Whether the overland party cursor is on screen. eclvm.pas:EclPicture,
    /// lines 353-358: a big picture (112 and above) replaces the whole map
    /// area, and only the overland map (121) redraws the cursor; any other
    /// big picture sets the special view and leaves the cursor off until
    /// the map is shown again. Smaller pictures leave the map, and the
    /// cursor, under them. eclvm.pas:EnterCamp, line 1784 draws the cursor
    /// after camp whatever picture is up, so it shows over a big picture
    /// until another big picture covers it.
    /// </summary>
    public bool OverlandCursorVisible =>
        IsOverland &&
        (overlandCursorDrawnAfterCamp ||
         !(ScenePictureId >= ExplorationEclEventHandler.BigPictureFirstId &&
           ScenePictureId != ExplorationEclEventHandler.OverlandMapPictureId));

    /// <summary>
    /// Whether the screen shows the view frame (inset, divider and party
    /// panel) that ECL CLEAR BOX drew, rather than the overland's row
    /// divider. The original keeps the frame on screen after the script
    /// switches back to the overland interface (ECL1 #17 writes VIEW_3D 1,
    /// CLEAR BOX, VIEW_3D 0, then a small picture), so it is state the
    /// script leaves behind, not a function of the interface.
    /// </summary>
    public bool ViewFrameVisible { get; private set; }

    /// <summary>
    /// The position-and-time line CLEAR BOX printed in the view frame, or
    /// null when none is on screen (charhlp.pas:PrintPositionAndTime,
    /// lines 1562-1598, which prints nothing in the overland interface).
    /// </summary>
    public string? PositionAndTime { get; private set; }

    /// <summary>
    /// zone0^.areaView ($270) is nonzero: DisplayNoncombatInterface then
    /// leaves the 3D view's inset as it is (charhlp.pas:1546) and
    /// DisplayParty draws over the overland (line 530).
    /// </summary>
    public bool AreaView =>
        worldMemory.ReadWord(KrynnZone0Registers.AreaView) != 0;

    /// <summary>
    /// GDVars.viewColSky as mapview.pas:DisplayMapView sets it (lines
    /// 75-80): zone0^.skyIndexHighEvent ($1FC) when the event at the
    /// party's cell is above $7F, else zone0^.skyIndexNormal ($1FA),
    /// looked up in skyMapArr. Read on every frame, which also covers the
    /// redraw a script write to either word requests (eclmenu.pas:653-654).
    /// </summary>
    public byte SkyColor =>
        DungeonViewTables.SkyColor(worldMemory.ReadWord(
            Map.Event > 0x7F
                ? KrynnZone0Registers.SkyIndexHighEvent
                : KrynnZone0Registers.SkyIndexNormal));

    /// <summary>The sky pictures over the 3D view's backdrop.</summary>
    public IReadOnlyList<SkyPicturePlacement> SkyPictures =>
        ExplorationBackdropLayout.SkyPictures(
            SkyColor,
            Map.Event,
            Map.Facing,
            clock[GameClockUnit.Hour]);

    /// <summary>
    /// What charhlp.pas:DisplayNoncombatInterface (lines 1521-1560) draws
    /// for the map's interface state: in VIEW_3D the view frame, the 3D
    /// view or automap unless <see cref="AreaView"/>, the party roster
    /// and the position line; on the overland only the map.
    /// </summary>
    public NoncombatInterfaceLayout NoncombatLayout =>
        NoncombatInterface.Describe(
            InterfaceState,
            areaView: AreaView);

    /// <summary>
    /// The column of charhlp.pas:DisplayParty's roster on the map screen
    /// (lines 530-535), or null when it draws nothing.
    /// </summary>
    // Unimplemented: GDVars.specialView (eclvm.pas:358, set by a big
    // picture and cleared by CLEAR BOX, COMBAT and gameinit.pas:194, 312)
    // is not tracked, so a big picture shown in a 3D area and left after
    // the script ends does not hide the roster (charhlp.pas:530).
    public int? PartyPanelColumn =>
        NoncombatInterface.PartyPanelColumn(
            InterfaceState,
            AreaView,
            specialView: BigPictureShown);

    /// <summary>
    /// GDVars.specialView (eclvm.pas:355-358): a big picture other than
    /// the overland map (121) is up. It replaces the whole map area, draws
    /// the row divider in place of the view frame
    /// (portrait.pas:DisplayBigPic) and hides the party roster
    /// (charhlp.pas:530). Approximated by the picture on screen: CLEAR BOX
    /// and COMBAT, which clear the source flag, also clear the picture.
    /// </summary>
    public bool BigPictureShown =>
        ScenePictureId >= ExplorationEclEventHandler.BigPictureFirstId &&
        ScenePictureId != ExplorationEclEventHandler.OverlandMapPictureId;

    /// <summary>
    /// Starts one explore.pas:MapMainMenu call: line 324 clears
    /// zone1^.moveLocked, then the menu for the current interface is up.
    /// </summary>
    /// <returns>
    /// Null while the menu is up; otherwise the result of a MapMainMenu
    /// call that returned at once (the overland interface with
    /// zone0^.wildOn 0, line 420; <see cref="MapMainMenuSession.Begin"/>),
    /// which the host carries out like a chosen command.
    /// </returns>
    public MapMainMenuResult? BeginMapMenu()
    {
        // A Look's searchLocation run that paused for input has now ended
        // (eclvm.pas:GameLoop, line 2120 restores the flags before
        // MapMainMenu, line 2123).
        FinishLook();
        if (loopEntryPending)
        {
            // eclvm.pas:GameLoop, lines 2093-2096: once the initial entry
            // has ended, a game loaded into the 3D interface redraws the
            // noncombat interface unless something already cleared
            // enteringLoop; then the loop's first MapMainMenu (line 2103).
            loopEntryPending = false;
            // Lines 2092-2093: the initial entry ended in this script.
            StoreCurrentEclId();
            if (!IsOverland &&
                worldState is { IsRestored: true } &&
                enteringLoop)
            {
                DisplayNoncombatInterface();
            }
        }
        movementLock = 0;
        SynchronizeWorldState();
        // explore.pas, line 420: zone0^.wildOn ($3EE).
        return MapMenu.Begin(
            IsOverland,
            wildernessOn: worldMemory.ReadWord(
                KrynnZone0Registers.WildOn) != 0);
    }

    /// <summary>
    /// The map menu's Look (explore.pas:MapMainMenu, lines 362-368) and
    /// the <c>searchFlags &gt; 1</c> branch of eclvm.pas:GameLoop that
    /// follows it (lines 2107-2121). The menu sets bit 1 of searchFlags,
    /// prints the position line, advances ten minutes and ends. GameLoop
    /// then saves bit 0, sets searchFlags to 1, redraws the view, runs the
    /// searchLocation entry (and any NEW ECL, NewEclDone) and puts bit 0
    /// back, clearing the Look bit. No vmRun or ResolveMovement runs: the
    /// map menu is shown again.
    /// </summary>
    public void Look()
    {
        if (AwaitingEclInput || PartyDefeated)
        {
            return;
        }
        // The main menu has taken the bottom row.
        LeftoverBottomMenu = null;
        var flags = worldMemory.ReadWord(KrynnZone1Registers.SearchFlags);
        // Line 363: searchFlags or $02. The position line (line 364)
        // shows ' search' from bit 0 only (charhlp.pas:1595), at the time
        // before the ten minutes pass (line 365).
        worldMemory.WriteWord(
            KrynnZone1Registers.SearchFlags,
            (ushort)(flags | ExplorationSearchState.LookPending));
        PrintPositionAndTime();
        movement.BeginLook();
        SynchronizeWorldState();
        // Lines 366-367 end the menu; lines 464-467.
        EndMainMenu();
        // eclvm.pas:GameLoop, lines 2113-2116: searchBackup := searchFlags
        // and 1; searchFlags := 1; the view is redrawn (DisplayMapView).
        lookSearchBackup = (ushort)(flags & ExplorationSearchState.Searching);
        worldMemory.WriteWord(KrynnZone1Registers.SearchFlags, 1);
        encounterHandler.MonsterDisplay.ViewRedrawn();
        if (sceneScript is not null)
        {
            // Lines 2117-2119: the searchLocation entry, then NewEclDone
            // when it loaded a NEW ECL.
            BeginEclRun();
            var messages = new List<string>();
            try
            {
                scripts.Run(new(
                    sceneScript,
                    EclEntryPoint.SearchLocation,
                    worldMemory));
                ApplyEclResults(messages);
                RunNewScriptTransitions(messages);
            }
            catch (EclInteractionRequiredException interaction)
            {
                // The flags are put back once the script has ended, before
                // the map menu shows (BeginMapMenu).
                EnterInteraction(interaction, messages);
                return;
            }
            catch (Exception exception) when (IsEclFailure(exception))
            {
                SceneText = string.Join(
                    " ",
                    messages.Concat(Ecl.Messages));
                Status = exception.Message;
                FinishLook();
                return;
            }
            SceneText = string.Join(" ", messages);
        }
        Status = "Looked around.";
        FinishLook();
    }

    /// <summary>
    /// eclvm.pas:GameLoop, line 2120: searchFlags := searchBackup, which
    /// keeps the player's Search bit and clears the Look bit.
    /// </summary>
    private void FinishLook()
    {
        if (lookSearchBackup is not { } backup)
        {
            return;
        }
        lookSearchBackup = null;
        worldMemory.WriteWord(KrynnZone1Registers.SearchFlags, backup);
        search.CompleteLook();
        Searching = backup != 0;
        if (search.IsSearching != Searching)
        {
            search.ToggleSearch();
        }
        SynchronizeWorldState();
    }

    /// <summary>
    /// The end of a map menu command the host ran over the map
    /// (<c>CampScreenSession</c> with a <c>CampMapCommand</c>): Cast's
    /// camp.pas:NoncombatCastMenu or View's viewchar.pas:ViewCharMenu
    /// (explore.pas, lines 346-353). <paramref name="redraw"/> is whether DisplayNoncombatInterface ran
    /// (camp.pas:308, viewchar.pas:383), which prints the position line
    /// again. The map menu stays up.
    /// </summary>
    public void ReturnToMapMenu(bool redraw)
    {
        if (redraw)
        {
            DisplayNoncombatInterface();
        }
    }

    /// <summary>
    /// Up or Down in the 3D command menu (explore.pas:MapMainMenu,
    /// lines 370-374): viewchar.pas:SelectPrevNextChar (lines 1086-1109)
    /// moves curChar, then DisplayParty redraws the roster with it
    /// highlighted (the host draws the roster from <c>Party.Current</c>
    /// every frame) and PrintPositionAndTime prints the position line.
    /// The menu stays up.
    /// </summary>
    public void SelectCharacter(MapMainMenuCharacterStep step)
    {
        // Unimplemented: viewchar.pas:1090, nothing changes while mouseOn
        // and mouseButtonSeen <> 0; the port does not track mouseButtonSeen (docs/archived/cok/completed/map-menu.md,
        // task 13).
        if (party.Members.Count > 0)
        {
            if (step == MapMainMenuCharacterStep.Previous)
            {
                // Lines 1094-1100: from the head, the last member;
                // else the member whose next is curChar.
                party.SelectPrevious();
            }
            else
            {
                // Lines 1101-1103: curChar^.next, or the head (p's
                // starting value) after the last member.
                party.SelectNext();
            }
        }
        // charhlp.pas:DisplayParty(curChar), line 372, is the host's
        // per-frame roster; line 373: PrintPositionAndTime.
        PrintPositionAndTime();
    }

    /// <summary>
    /// A turn in the 3D Exit menu (explore.pas:MapMainMenu, lines
    /// 389-414): the new facing and wall ahead, the step sound
    /// (soundIds[6]) for Left and Right only, the redrawn view and the
    /// position line. The menu stays up. Nothing happens outside movement
    /// mode, where the source shows the command menu instead.
    /// </summary>
    private void Turn(ExplorationInput input, bool sound)
    {
        var (turn, _) = movement.Move3D(input, Searching);
        if (turn.Action is null)
        {
            return;
        }
        if (sound)
        {
            soundCommand?.Invoke(KrynnSoundCommands.Step);
        }
        SynchronizeWorldState();
        PrintPositionAndTime();
        Status = $"Facing {Map.Facing}.";
    }

    /// <summary>
    /// charhlp.pas:PrintPositionAndTime (lines 1562-1598) from the map:
    /// nothing in the overland interface (line 1571), else the line from
    /// zone 0's areaLock ($1F6), view3dFlag ($1CC) and facingOffset
    /// ($3FE), the clock, and the search bit.
    /// </summary>
    /// <summary>
    /// explore.pas:MapMainMenu 'A', lines 339-345: with zone0^.areaLock
    /// clear, or the developer password given, the automap is toggled and
    /// the view redrawn; otherwise 'Not Here' in yellow on black for one
    /// PauseOnly. The menu stays up either way.
    /// </summary>
    private void ToggleAutomap()
    {
        // PORT DEFECT: explore.pas:340 compares ParamStr(2) with cmpStr
        // (modeinit.pas:10, an item-name part). The port has no second
        // command-line parameter; DeveloperUnlocked (the host's
        // --developer switch) stands in for a match.
        const string developerPassword = "--developer";
        var automap = movement.ToggleAutomap(
            AutomapVisible,
            areaLocked: worldMemory.ReadWord(
                KrynnZone0Registers.AreaLock) != 0,
            DeveloperUnlocked ? developerPassword : string.Empty,
            developerPassword);
        if (!automap.Allowed)
        {
            // textrend.pas:506-512 PrintAndPause('Not Here', Yellow,
            // Black).
            timeMessages.Enqueue(
                CreatureMessage.PrintAndPause("Not Here", 14, 0));
            return;
        }
        AutomapVisible = automap.AutomapEnabled;
        Status = AutomapVisible
            ? "Automap displayed."
            : "Local view displayed.";
    }

    /// <summary>
    /// charhlp.pas:DisplayNoncombatInterface (lines 1521-1560) for the
    /// map's interface. VIEW_3D (lines 1544-1551): the view frame, the 3D
    /// view unless zone0^.areaView, the roster and the position line, and
    /// enteringLoop cleared. OVERLAND (lines 1552-1553): only the map.
    /// The host draws the frame, view and roster from
    /// <see cref="NoncombatLayout"/> every frame, so what this changes is
    /// the printed position line.
    /// </summary>
    private void DisplayNoncombatInterface()
    {
        var layout = NoncombatLayout;
        if (layout.PositionAndTime)
        {
            PrintPositionAndTime();
        }
        if (layout.ClearsEnteringLoop)
        {
            enteringLoop = false;
        }
    }

    private void PrintPositionAndTime()
    {
        if (IsOverland)
        {
            return;
        }
        PositionAndTime = PositionAndTimeLine.Format(
            Map.X,
            Map.Y,
            (byte)Map.Facing,
            unchecked((byte)worldMemory.ReadWord(
                KrynnZone0Registers.FacingOffset)),
            view3d: worldMemory.ReadWord(
                KrynnZone0Registers.View3D) != 0,
            worldMemory.ReadWord(
                KrynnZone0Registers.AreaLock) != 0,
            clock[GameClockUnit.Hour],
            clock[GameClockUnit.TenMinutes] * 10 +
                clock[GameClockUnit.Minute],
            Searching
                ? PositionAndTimeSuffix.Search
                : PositionAndTimeSuffix.None);
    }
    public int ScenePictureFrame { get; private set; }
    private int nextScenePictureFrame;

    public IReadOnlyList<WallSetDefinition?> WallSets => wallSets;

    public IReadOnlyList<DaxPicture?> WallSymbols => wallSymbols;

    public bool AwaitingEclInput => pendingInteraction is not null;

    public bool SceneCompleted { get; private set; }
    public bool PartyDefeated { get; private set; }

    public bool CampEntryReady => campEntryReady;

    public EclEventKind? InteractionKind =>
        pendingInteraction?.EclEvent.Kind;

    /// <summary>The pending DAMAGE left no one in play.</summary>
    public bool DamageKilledParty =>
        InteractionKind == EclEventKind.Damage &&
        pendingInteraction!.Session.State.PartyDefeated;

    public string InteractionTitle =>
        InteractionKind == EclEventKind.Damage
            ? pendingInteraction!.Session.State.PartyDefeated
                ? "The entire party is killed!"
                : "Damage suffered."
            :
        pendingInteraction?.EclEvent.Text ??
        "ECL INPUT";

    public IReadOnlyList<string> InteractionOptions =>
        ActiveEncounterMenu is { } encounterMenu
            ? encounterMenu.Options
            : pendingInteraction?.EclEvent.Options ?? [];

    /// <summary>
    /// The bottom-row query of a pending WHO, or null when none is
    /// pending. charhlp.pas:SelectChar, line 1704 asks MenuHorizontal
    /// with query + ' ' in LightMagenta, then 'Select' (allowExit False,
    /// line 1699; LightGreen, highlight White). Both pass through a
    /// TStr40, so the query keeps at most 40 characters
    /// (eclvm.pas:EclWho, line 1643; charhlp.pas, line 242).
    /// </summary>
    // Unimplemented: picking the character by clicking its name in the party list (charhlp.pas:SelectChar, 1690-1725).
    public string? CharacterPickQuery =>
        InteractionKind == EclEventKind.SelectCharacter
            ? Truncate40(Truncate40(InteractionTitle) + " ")
            : null;

    private static string Truncate40(string value) =>
        value.Length > 40 ? value[..40] : value;

    /// <summary>
    /// The pending HORIZONTAL MENU as the source shows and answers it, or
    /// null when no horizontal menu is pending.
    /// </summary>
    public ScriptMenuSelect? HorizontalMenu
    {
        get
        {
            if (pendingInteraction is not
                {
                    EclEvent.Kind:
                        EclEventKind.HorizontalMenu or
                        EclEventKind.EncounterMenu or
                        EclEventKind.Parlay,
                } interaction ||
                InteractionOptions.Count == 0)
            {
                return null;
            }
            // ENCOUNTER MENU's entries change between passes (ADVANCE
            // becomes PARLAY at distance 0), so the menu is rebuilt when
            // they do. Its '~' menu (eclvm.pas:EclEncounter, lines
            // 1310-1313) is the one EclHMenu would build from the same
            // words, with the same colors (line 1314) and no Enter alone
            // (enterOk False).
            var options = string.Join(' ', InteractionOptions);
            if (!ReferenceEquals(horizontalMenuSource, interaction) ||
                horizontalMenuText != options)
            {
                // PARLAY's menu (eclvm.pas:EclParlay, lines 1432-1433) is
                // also the one EclHMenu builds from its words, with the
                // same colors and no Enter alone, after a one-space query.
                // Its highlight starts where the last horizontal menu left
                // it (ResetInteractionInput, SharedHorizontalChoice).
                // After the answer PARLAY's menu stays on the bottom row
                // (LeftoverBottomMenu).
                var built = string.Join(' ', InteractionOptions.Select(value => "~" + value));
                if (built.Length > MaximumMenuLength)
                {
                    built = built[..MaximumMenuLength];
                }
                horizontalMenu = new ScriptMenuSelect(new HorizontalMenuView(menuBlank, new HorizontalMenu()));
                horizontalMenu.Open(
                    menuScratch,
                    interaction.EclEvent.Kind == EclEventKind.Parlay
                        ? EclParlayMenu.Query
                        : string.Empty,
                    built,
                    enterAllowed: false,
                    InteractionSelection,
                    answerByHotkey: true,
                    maximumShown: MaximumShownMenuLength);
                horizontalMenuSource = interaction;
                horizontalMenuText = options;
            }
            return horizontalMenu;
        }
    }

    public int InteractionSelection { get; private set; }

    /// <summary>
    /// PARLAY's menu, left on the bottom row with the answer highlighted
    /// after the script went on and ended, or null. eclvm.pas:EclParlay
    /// (lines 1433-1437) does not clear the row (EclHMenu does, line 686),
    /// so the menu stays under the reply the script prints
    /// (textrend.pas:displayMessageWindow leaves row 24 alone unless the
    /// window fills), until the main menu redraws the row when the script
    /// ends (explore.pas:MapMainMenu). The port types the reply after the
    /// run, so the presentation keeps this row until the reply is shown,
    /// then calls <see cref="ClearLeftoverBottomMenu"/>. A later pause
    /// draws its own bottom row, so none is kept then.
    /// </summary>
    public (ScriptMenuSelect Menu, int Selection)? LeftoverBottomMenu
    {
        get;
        private set;
    }

    /// <summary>The bottom row has been drawn over (the main menu).</summary>
    public void ClearLeftoverBottomMenu() => LeftoverBottomMenu = null;

    public string InteractionInput { get; private set; } =
        string.Empty;

    public bool InitializeScene()
    {
        SceneCompleted = false;
        // eclvm.pas:GameLoop, lines 2064-2068: enteringLoop is 1 unless
        // there is no previous script (a new game, which starts in ECL
        // 36).
        enteringLoop = worldState is null || worldState.PreviousEclId != 0;
        // Lines 2060-2063.
        filesLoaded = false;
        mapLoaded = false;
        piecesLoaded = false;
        loopEntryPending = true;
        if (sceneScript is null)
        {
            SceneCompleted = true;
            return true;
        }

        // eclvm.pas:GameLoop, lines 2057 and 2062: the loop starts with the
        // current character saved and nothing to restore.
        partyHandler.SavedCharacter.Save();
        partyHandler.SavedCharacter.ClearRestorePending();
        BeginEclRun();
        // eclvm.pas:GameLoop, lines 2079-2081: EclInit before the initial
        // entry.
        InitializeEcl();
        var messages = new List<string>();
        try
        {
            scripts.Run(new(
                sceneScript,
                EclEntryPoint.InitialEntry,
                worldMemory));
            ApplyEclResults(messages);
            RunNewScriptTransitions(messages);
            SceneCompleted = true;
        }
        catch (EclInteractionRequiredException interaction)
        {
            EnterInteraction(interaction, messages);
            return true;
        }
        catch (Exception exception) when (IsEclFailure(exception))
        {
            Status = exception.Message;
            SceneText = string.Join(
                " ",
                messages);
            return false;
        }

        SceneText = string.Join(" ", messages);
        return true;
    }

    /// <summary>
    /// The Encamp branch of eclvm.pas:GameLoop (lines 2107-2112): the menu
    /// returned 'E', so Camp.PrimeCamp and EclVm.EnterCamp run the
    /// preCampCheck entry (line 1775) and then the camp menu. No vmRun and
    /// no ResolveMovement follow; the loop shows the map menu again (lines
    /// 2122-2125), which the host does once the camp returns
    /// (<see cref="ReturnFromCamp"/>).
    /// </summary>
    // SOURCE DEFECT: eclvm.pas:EnterCamp (lines 1769-1785) does not test
    // partyDefeated after preCampCheck, so a party killed in a pre-camp
    // combat is still shown Camp.CampMainMenu before GameLoop (line 2107)
    // sees the defeat.
    // PORT DEFECT: a defeat in the pre-camp script ends camp entry
    // (campEntryPending is cleared in SubmitCombat and SubmitInteraction),
    // so the port goes straight to the defeat handling without the camp
    // menu.
    public bool BeginCamp()
    {
        if (AwaitingEclInput || PartyDefeated)
        {
            return false;
        }
        campEntryReady = false;
        campEntryPending = true;
        // explore.pas:MapMainMenu, line 356: Encamp sets horizontalChoice
        // to 1 before the pre-camp script runs.
        horizontalChoice.Value = 0;
        // Encamp ends the main menu (explore.pas, lines 352-356), which
        // clears the message window by bottomClear (lines 464-467).
        EndMainMenu();
        if (sceneScript is null)
        {
            campEntryPending = false;
            campEntryReady = true;
            return true;
        }

        return RunCampEntryPoint(
            EclEntryPoint.PreCampCheck,
            enteredFromCamp: false);
    }

    /// <summary>
    /// camp.pas:CampMainMenu's epilogue (lines 1191-1197) as the camp
    /// returns to the map: the interface state is the map's again, so
    /// PrintPositionAndTime prints the map's line (nothing overland,
    /// charhlp.pas:1571), and the message window is cleared
    /// (ClearMessageWindow). ClearBottomLine (camp.pas:1198) is the map
    /// menu's BottomLine.Clear in MonoGameExploration.
    /// <paramref name="campHighlight"/> is the camp menu's highlight when
    /// it ended: horizontalChoice is shared, so the map menu shown next by
    /// eclvm.pas:GameLoop (line 2123) starts on it (menucore.pas:209-210
    /// takes it back to 1 when it is past the menu's options). Null keeps
    /// the map's highlight.
    /// </summary>
    public void ReturnFromCamp(int? campHighlight)
    {
        PrintPositionAndTime();
        ClearMessageWindow();
        if (campHighlight is { } highlight)
        {
            horizontalChoice.Value = highlight;
        }
    }

    /// <summary>
    /// eclvm.pas:EnterCamp, lines 1776-1778, for a camp that ended with an
    /// interrupted rest: the interface is redrawn and the campInterrupted
    /// entry runs. The epilogue (<see cref="EndCamp"/>) follows once the
    /// script ends, here or after the prompts and combat it pauses for.
    /// </summary>
    public bool RunCampInterrupted()
    {
        campEntryPending = false;
        campEntryReady = false;
        campInterruptedRunning = true;
        // PORT DEFECT: the camp menus' highlight (camp.pas) is not shared
        // with exploration, so the interrupted-camp script starts with
        // the first option where the source keeps what camp left.
        horizontalChoice.Value = 0;
        // eclvm.pas:EnterCamp, lines 1777-1778: the interface is redrawn
        // before the campInterrupted entry.
        DisplayNoncombatInterface();
        if (sceneScript is null)
        {
            EndCamp();
            return true;
        }

        return RunCampEntryPoint(
            EclEntryPoint.CampInterrupted,
            enteredFromCamp: true);
    }

    /// <summary>
    /// eclvm.pas:EnterCamp, lines 1781-1784, after the camp menu (and the
    /// camp-interrupted script, when the rest was interrupted): the map
    /// view is drawn again with pictureRedrawRequested set unless an area
    /// view is up, recentlySaved is cleared, and the overland party cursor
    /// is drawn unless an area view is up. The host calls this when the
    /// camp ended without an interruption; <see cref="RunCampInterrupted"/>
    /// calls it once its script has ended.
    /// </summary>
    // PORT DEFECT: the source draws the cursor once (mapcurs.pas:27-37)
    // and a later redraw that draws no cursor hides it; the port keeps it
    // shown (OverlandCursorVisible) until a big picture covers it.
    public void EndCamp()
    {
        campInterruptedRunning = false;
        // Line 1781: pictureRedrawRequested := 1; line 1782.
        if (!AreaView)
        {
            DisplayMapViewAfterCamp();
        }
        // Line 1783.
        ClearRecentlySaved?.Invoke();
        // Line 1784: view3dFlag and areaView both clear, the overland.
        if (overland is not null && !AreaView)
        {
            overlandCursorDrawnAfterCamp = true;
        }
    }

    /// <summary>
    /// mapview.pas:DisplayMapView (lines 73-98) with pictureRedrawRequested
    /// set and no area view: nothing after a defeat (line 75); in the 3D
    /// view the 3D view drawn over the picture box (lines 76-93); on the
    /// overland the big picture drawn again under the row divider (line
    /// 95, portrait.pas:DisplayBigPic, lines 255-261).
    /// </summary>
    // PORT DEFECT: line 74 skips the overland redraw when GDVars.picArcId,
    // the loaded animation, is 9; the port does not track it (see
    // CampPictureLoadSounds), so the redraw always runs.
    // PORT DEFECT: the source redraws bigPicBuf, the last big picture
    // loaded; the port has one picture slot, so a small picture shown on
    // the overland stays where the source draws the big picture over it.
    private void DisplayMapViewAfterCamp()
    {
        if (PartyDefeated)
        {
            return;
        }
        if (overland is null)
        {
            // view3d.pas:Display3DMapView covers the sprite and any
            // picture in the view box.
            encounterHandler.MonsterDisplay.ViewRedrawn();
            ScenePicture = null;
            ScenePictureId = null;
            ScenePictureFrame = 0;
            nextScenePictureFrame = 0;
            return;
        }
        // border.pas:DrawRowDivider replaces CLEAR BOX's view frame and the
        // position line in it.
        ViewFrameVisible = false;
        PositionAndTime = null;
    }

    // The camp-interrupted script ended in a resumed run: the rest of
    // eclvm.pas:EnterCamp follows (lines 1781-1784).
    private void EndCampAfterInterruptedRun()
    {
        if (campInterruptedRunning && pendingInteraction is null)
        {
            EndCamp();
        }
    }

    public bool ConsumeCampEntry()
    {
        var ready = campEntryReady;
        campEntryReady = false;
        return ready;
    }

    public bool ConsumeMainMenuEntry()
    {
        var ready = mainMenuEntryReady;
        mainMenuEntryReady = false;
        return ready;
    }

    public ushort TrainingMask =>
        worldMemory.ReadWord(KrynnZone1Registers.TrainingMask);

    /// <summary>
    /// The list of VERTICAL MENU (eclvm.pas:EclVMenu, lines 603-640; eclmenu.pas:EclVerticalMenu, lines 970-984), on the shared
    /// vertical menu, or null when none is pending.
    /// </summary>
    public VerticalMenuView? VerticalMenu
    {
        get
        {
            if (InteractionKind != EclEventKind.VerticalMenu || InteractionOptions.Count == 0)
            {
                return null;
            }
            if (!ReferenceEquals(verticalMenuSource, pendingInteraction))
            {
                // Line 618: horizontalChoice := 1.
                horizontalChoice.Value = 0;
                var font = MenuFont ?? menuBlank;
                var bottom = new HorizontalMenuView(font, new HorizontalMenu { SelectedChoice = 1 });
                bottom.Menu.EnableChoices(1);
                verticalMenu = new VerticalMenuView(font, bottom, new MenuClickContext());
                VerticalMenuCanvas.Clear();
                verticalMenu.Open(
                    VerticalMenuCanvas,
                    string.Empty,
                    "Select",
                    InteractionOptions.Select(option => new VerticalMenuRow(option)).ToArray(),
                    ulCol: 1,
                    ulRow: VerticalMenuFirstRow,
                    lrCol: 38,
                    lrRow: 22,
                    withExit: false,
                    highestChoice: 1,
                    top: 0,
                    index: 0,
                    redraw: true);
                verticalMenuSource = pendingInteraction;
            }
            return verticalMenu;
        }
    }

    /// <summary>WHO's prompt and its one word, or null when no pick is pending.</summary>
    public ScriptMenuSelect? CharacterPickMenu
    {
        get
        {
            if (CharacterPickQuery is not { } query)
            {
                return null;
            }
            pickMenu ??= new ScriptMenuSelect(new HorizontalMenuView(menuBlank, new HorizontalMenu()));
            pickMenu.Open(menuScratch, query, ScriptMenuSelect.SelectWord, enterAllowed: false);
            return pickMenu;
        }
    }

    /// <summary>
    /// One key in a script's horizontal menu or WHO's party member prompt (see <see cref="ScriptMenuSelect"/>).
    /// </summary>
    /// <returns>True when the key chose a word, moved the highlight or changed the current member.</returns>
    public bool PressInteractionKey(MenuKey key)
    {
        if (VerticalMenu is { } list)
        {
            return ApplyVerticalMenu(list, list.PressKey(VerticalMenuCanvas, key.Value, key.Extended));
        }
        if (InteractionKind is EclEventKind.InputString or EclEventKind.InputNumber)
        {
            return PressPromptKey(key);
        }
        return OpenScriptMenu() is { } menu &&
            ApplyScriptMenu(menu, menu.PressKey(menuScratch, key.Value, key.Extended));
    }

    /// <summary>A click on a character cell while a script menu is up (menucore.pas, lines 278-361).</summary>
    public bool ClickInteraction(int column, int row)
    {
        var context = new MenuClickContext
        {
            Interface = IsOverland
                ? ModernGoldBox.Presentation.Menus.InterfaceState.Overland
                : ModernGoldBox.Presentation.Menus.InterfaceState.View3D,
        };
        if (VerticalMenu is { } list)
        {
            return ApplyVerticalMenu(list, list.PressClick(VerticalMenuCanvas, column, row, context));
        }
        return OpenScriptMenu() is { } menu &&
            ApplyScriptMenu(menu, menu.PressClick(menuScratch, column, row, context));
    }

    private bool ApplyVerticalMenu(VerticalMenuView list, VerticalMenuResult? result)
    {
        var moved = InteractionSelection != list.Index;
        InteractionSelection = list.Index;
        // eclvm.pas:EclVMenu stores the cursor's row, also after Escape.
        return result is null ? moved : SubmitInteraction((byte)list.Index);
    }

    // textrend.pas:ReadString (lines 415-448) and ReadNumber (lines 450-462), one key at a time: the reply is in capitals, Escape ends
    // the line as Enter does, and a number that does not read is asked for again.
    private bool PressPromptKey(MenuKey key)
    {
        if (!ReferenceEquals(promptSource, pendingInteraction))
        {
            promptSource = pendingInteraction;
            stringPrompt = null;
            numberPrompt = null;
            if (InteractionKind == EclEventKind.InputString)
            {
                stringPrompt = new(menuBlank);
                stringPrompt.Begin(menuScratch, string.Empty, 10, 0, (byte)(pendingInteraction!.EclEvent.MaximumLength ?? 40));
            }
            else
            {
                numberPrompt = new(menuBlank);
                numberPrompt.Begin(menuScratch, string.Empty, 10, 0);
            }
        }
        if (stringPrompt is { } line)
        {
            var reply = line.PressKey(menuScratch, key.Value, key.Extended);
            InteractionInput = reply ?? line.Text;
            return reply is null || SubmitInteraction(null);
        }
        var number = numberPrompt!.PressKey(menuScratch, key.Value, key.Extended);
        InteractionInput = number?.ToString() ?? numberPrompt.Text;
        return number is null || SubmitInteraction(null);
    }

    private ScriptMenuSelect? OpenScriptMenu()
    {
        if (HorizontalMenu is { } menu)
        {
            menu.Reopen(menuScratch, InteractionSelection);
            return menu;
        }
        return CharacterPickMenu;
    }

    private bool ApplyScriptMenu(ScriptMenuSelect menu, ScriptMenuAnswer answer)
    {
        var moved = false;
        if (menu != pickMenu)
        {
            moved = InteractionSelection != menu.Selection;
            InteractionSelection = menu.Selection;
        }
        if (answer.MemberKey != 0)
        {
            // viewchar.pas:SelectPrevNextChar (lines 1086-1103) and charhlp.pas:SelectChar (lines 1708-1723): Up the previous member,
            // wrapping to the last, and Down the next, wrapping to the first. The current character changes at once.
            if (answer.MemberKey == MenuScanCode.Up)
            {
                party.SelectPrevious();
            }
            else
            {
                party.SelectNext();
            }
            return true;
        }
        if (answer.Choice is { } choice)
        {
            return SubmitInteraction(menu == pickMenu ? null : (byte)choice);
        }
        return moved;
    }

    // The number Enter gives: the hotkey of the highlighted word (menucore.pas, line 361).
    private byte? SelectedAnswer()
    {
        if (HorizontalMenu is not { } menu)
        {
            return null;
        }
        menu.Reopen(menuScratch, InteractionSelection);
        return (byte)(menu.PressKey(menuScratch, '\r', false).Choice ?? NoOption);
    }

    /// <summary>The answer for a hotkey that names no option (eclmenu.pas, line 965).</summary>
    public const byte NoOption = 255;

    /// <summary>A character typed for INPUT STRING or INPUT NUMBER (textrend.pas:ReadString takes ' ' to 'z').</summary>
    public void TypeInteraction(char character)
    {
        if (InteractionKind is EclEventKind.InputNumber or EclEventKind.InputString &&
            character is >= ' ' and <= 'z')
        {
            PressPromptKey(MenuKey.Character(character));
        }
    }

    /// <summary>Enter on what is pending.</summary>
    public bool SubmitInteraction() =>
        InteractionKind is EclEventKind.InputNumber or EclEventKind.InputString
            ? PressPromptKey(MenuKey.Enter)
            : SubmitInteraction(null);

    private bool SubmitInteraction(byte? menuAnswer)
    {
        if (pendingInteraction is null)
        {
            return false;
        }
        var parlayMenu =
            InteractionKind == EclEventKind.Parlay &&
            HorizontalMenu is { } answeredMenu
                ? (answeredMenu, InteractionSelection)
                : ((ScriptMenuSelect, int)?)null;
        // The answered menu leaves its highlight in horizontalChoice: the
        // hotkey's option (menucore.pas, lines 401-409) or the one Enter
        // took (line 363). HORIZONTAL MENU, ENCOUNTER MENU and PARLAY ask
        // with MenuHorizontal; WHO's one-option 'Select' leaves the first
        // (charhlp.pas:SelectChar, line 1704; menucore.pas, lines 209-210).
        if (InteractionKind is
                EclEventKind.HorizontalMenu or
                EclEventKind.EncounterMenu or
                EclEventKind.Parlay &&
            !EncounterWindowPending)
        {
            horizontalChoice.Value = InteractionSelection;
        }
        else if (InteractionKind == EclEventKind.SelectCharacter)
        {
            horizontalChoice.Value = 0;
        }
        if (InteractionKind == EclEventKind.Print &&
            Ecl.AdvanceMessagePage())
        {
            SceneText = string.Join(
                " ",
                Ecl.Messages);
            Status = "Press any key to continue.";
            return true;
        }
        if (DamagePages() is { } damage &&
            damage.Advance())
        {
            Status = "Press any key to continue.";
            return true;
        }

        // The window was cleared for each new page, so only the last one stays for the text after it.
        if (DamagePages() is { PageCount: > 1 } lastPage && windowCarry.Count > 0)
        {
            windowCarry.Clear();
            windowCarry.Add("\n" + lastPage.CurrentPage);
        }

        string? encounterOutcomeMessage = null;
        EclEventResponse response;
        if (InteractionKind == EclEventKind.SelectCharacter)
        {
            // charhlp.pas:SelectChar, line 1701: Enter makes MenuHorizontal
            // return the highlighted option's hotkey, 'S' (menucore.pas,
            // lines 359-363), which ends the pick on the member chosen.
            // WHO takes no answer; the pick is already current.
            response = new();
        }
        else if (ActiveEncounterMenu is { } encounterMenu)
        {
            if (EncounterWindowPending)
            {
                return false;
            }
            var shown = SceneText;
            var answer = menuAnswer ??
                SelectedAnswer() ??
                NoOption;
            var step = encounterHandler.AnswerMenu(
                pendingInteraction.Session,
                answer);
            ShowMonsterCloseUp(ApplyMonsterViewRequests());
            if (step.Repeat)
            {
                // eclvm.pas:EclEncounter, lines 1273-1314 never resets
                // GDVars.horizontalChoice, so the next pass starts on the
                // option just answered (ResetInteractionInput).
                encounterWindowBase = shown;
                encounterNotice = step.Message;
                ResetInteractionInput();
                Status = $"ECL prompt: {InteractionTitle}";
                return true;
            }
            // "The monsters flee." stays in the window after the menu
            // (lines 1359-1361, 1367-1369).
            encounterOutcomeMessage = step.Message;
            encounterWindowBase = null;
            encounterNotice = null;
            // Every pass typed the window over (lines 1276-1309), so no
            // earlier line is carried past the menu.
            ClearCarriedLines();
            response = new(Number: step.Result);
        }
        else if (InteractionKind is
            EclEventKind.VerticalMenu or
            EclEventKind.HorizontalMenu or
            EclEventKind.Parlay)
        {
            if (InteractionOptions.Count == 0)
            {
                Status = "The ECL menu has no choices.";
                return false;
            }
            // eclmenu.pas:MenuHorizontalCharacterSelect, lines 956-966:
            // a horizontal menu stores the hotkey's place, not the
            // highlight's.
            response = new(
                Number: menuAnswer ??
                    SelectedAnswer() ??
                    checked((ushort)InteractionSelection));
        }
        else if (InteractionKind ==
                 EclEventKind.InputNumber)
        {
            if (!ushort.TryParse(
                    InteractionInput,
                    out var number))
            {
                Status = "Enter a valid number.";
                return false;
            }
            response = new(Number: number);
        }
        else
        {
            response = new(Text: InteractionInput);
        }

        var interaction = pendingInteraction;
        pendingInteraction = null;
        LeftoverBottomMenu = null;
        BeginEclRun();
        var messages = new List<string>();
        if (encounterOutcomeMessage is not null)
        {
            messages.Add(encounterOutcomeMessage);
        }
        try
        {
            if (interaction.EclEvent.Kind is
                EclEventKind.Print or
                EclEventKind.Damage or
                EclEventKind.SelectCharacter)
            {
                scripts.Continue(interaction.Session);
            }
            else
            {
                scripts.Resume(
                    interaction.Session,
                    interaction.EclEvent,
                    response);
            }
            ApplyEclResults(messages);
            if (interaction.Session.State.PartyDefeated)
            {
                PartyDefeated = true;
                campEntryPending = false;
                campEntryReady = false;
            }
            else
            {
                RunNewScriptTransitions(messages);
            }
            // The script ran on to its end with PARLAY's menu still on
            // the bottom row; a pause in between would have drawn over it.
            if (pendingInteraction is null)
            {
                LeftoverBottomMenu = parlayMenu;
            }
        }
        catch (EclInteractionRequiredException next)
        {
            EnterInteraction(next, messages);
            return true;
        }

        catch (Exception exception) when (IsEclFailure(exception))
        {
            Status = exception.Message;
            SceneText = string.Join(
                " ",
                messages);
            EndCampAfterInterruptedRun();
            return false;
        }

        SceneText = string.Join(" ", messages);
        if (PartyDefeated)
        {
            Status = "The entire party is killed!";
        }
        else if (campEntryPending)
        {
            campEntryPending = false;
            campEntryReady = true;
            Status = "Pre-camp scene continued.";
        }
        else
        {
            Status = "ECL scene continued.";
        }
        ResetInteractionInput();
        EndCampAfterInterruptedRun();
        return true;
    }

    public bool SubmitAutomaticInteraction()
    {
        if (InteractionKind == EclEventKind.Damage)
        {
            var completed = SubmitInteraction();
            if (completed && !AwaitingEclInput)
            {
                SceneCompleted = true;
            }
            return completed;
        }
        if (pendingInteraction?.EclEvent.Kind is not
            (EclEventKind.Print or
             EclEventKind.Delay or
             EclEventKind.AdvancePictureFrame))
        {
            return false;
        }
        if (pendingInteraction.EclEvent.Kind ==
                EclEventKind.Print &&
            Ecl.AdvanceMessagePage())
        {
            SceneText = string.Join(
                " ",
                Ecl.Messages);
            return true;
        }

        var interaction = pendingInteraction;
        pendingInteraction = null;
        BeginEclRun();
        var messages = new List<string>();
        try
        {
            scripts.Continue(interaction.Session);
            ApplyEclResults(messages);
            RunNewScriptTransitions(messages);
            SceneCompleted = true;
        }
        catch (EclInteractionRequiredException next)
        {
            ApplyEclResults(
                messages,
                next.EclEvent.Kind == EclEventKind.Damage);
            pendingInteraction = next;
            ResetInteractionInput();
            SceneCompleted = false;
        }
        catch (Exception exception) when (IsEclFailure(exception))
        {
            Status = exception.Message;
            SceneText = string.Join(" ", messages);
            EndCampAfterInterruptedRun();
            return false;
        }

        // eclvm.pas:EclPrint, lines 412-427: the typed text stays in its
        // window (rows 17-22) until the next print or a CLEAR BOX
        // replaces it; a Delay or picture step leaves it. The demo reads
        // no key to dismiss it, so a step with nothing to print keeps it.
        if (messages.Count > 0 ||
            Ecl.PendingClearBox is not null)
        {
            SceneText = string.Join(" ", messages);
        }
        EndCampAfterInterruptedRun();
        return true;
    }

    /// <summary>
    /// DECIDED: user override. The script printed text and went straight
    /// to COMBAT, so the player is asked for a key before the screen changes;
    /// eclvm.pas:EclCombat, lines 903-1007, waits for none.
    /// </summary>
    public bool TextAwaitsKey =>
        InteractionKind == EclEventKind.Combat && Ecl.HasUnreadText;

    public void AcknowledgeText() => Ecl.AcknowledgeText();

    public bool SubmitCombat(
        CombatOutcome outcome,
        ushort sourceCombatResult,
        ushort monstersDefeated,
        bool bankFlagRaised,
        bool demo = false)
    {
        if (pendingInteraction is null ||
            pendingInteraction.EclEvent.Kind !=
                EclEventKind.Combat)
        {
            return false;
        }

        var interaction = pendingInteraction;
        var fought =
            EclCombatRouter.Route(encounter, worldMemory) ==
                EclCombatRoute.Fight;
        pendingInteraction = null;
        // PORT DEFECT: the combat screen's menus also leave
        // GDVars.horizontalChoice (combat.pas, lines 246 and 258;
        // cbtacts.pas, lines 1843 and 1856); its highlight is not shared,
        // so a menu after combat starts from the first option.
        horizontalChoice.Value = 0;
        // PORT DEFECT: combatst.pas:CombatStart, lines 823-828 frees the
        // portrait slots as combat begins; the port frees them as the
        // script takes the outcome. Nothing reads them in between.
        if (fought)
        {
            portraits.Reset();
            // The combat screen and the noncombat interface drawn after it
            // clear rows 1-22 (border.pas:DrawWindowFrame), so no earlier
            // line stays in the message window.
            windowCarry.Clear();
        }
        BeginEclRun();
        var messages = new List<string>();
        try
        {
            var response = new EclEventResponse(
                CombatOutcome: outcome,
                SourceCombatResult: sourceCombatResult,
                MonstersDefeated: monstersDefeated,
                PartyDefeated: !demo && outcome == CombatOutcome.PlayerDefeat,
                ResetPostCombatFlags: !demo,
                BankFlagRaised: bankFlagRaised);
            encounterHandler.CompleteCombat(interaction.Session, response);
            if (fought && overland is not null)
            {
                ShowOverlandMapPicture();
            }
            // eclvm.pas:EclCombat, lines 996-1004: back in the map's
            // interface, the noncombat interface is redrawn.
            DisplayNoncombatInterface();
            scripts.Resume(
                interaction.Session,
                interaction.EclEvent,
                response);
            ApplyEclResults(messages);
            if (!response.PartyDefeated)
            {
                RunNewScriptTransitions(messages);
            }
            SceneCompleted = true;
        }
        catch (EclInteractionRequiredException next)
        {
            SceneCompleted = false;
            EnterInteraction(next, messages);
            return true;
        }
        catch (Exception exception) when (IsEclFailure(exception))
        {
            Status = exception.Message;
            SceneText = string.Join(
                " ",
                messages);
            EndCampAfterInterruptedRun();
            return false;
        }

        SceneText = string.Join(" ", messages);
        if (outcome == CombatOutcome.PlayerDefeat)
        {
            campEntryPending = false;
            Status = "The party has been defeated.";
        }
        else if (campEntryPending)
        {
            campEntryPending = false;
            campEntryReady = true;
            Status =
                $"Pre-camp combat completed: {outcome}.";
        }
        else
        {
            Status = $"Combat scene continued: {outcome}.";
        }
        ResetInteractionInput();
        EndCampAfterInterruptedRun();
        return true;
    }

    public void Execute(ExplorationAction action)
    {
        if (AwaitingEclInput || PartyDefeated)
        {
            return;
        }
        // The main menu has taken the bottom row.
        LeftoverBottomMenu = null;
        // explore.pas:MapMainMenu: the step's scripts run after the
        // movement menu, whose one option ('Exit') brings horizontalChoice
        // back to 1 (menucore.pas, lines 209-210), and the other commands
        // that end the menu set it to 1 (explore.pas, lines 347-356, 434).
        // Area and Search keep the menu up and leave the highlight on
        // their option (lines 339-345, 358-361).
        if (action is not
            (ExplorationAction.ToggleAutomap or
             ExplorationAction.ToggleSearch))
        {
            horizontalChoice.Value = 0;
        }
        if (action is
            ExplorationAction.TurnLeft or
            ExplorationAction.TurnRight or
            ExplorationAction.TurnAround)
        {
            // The view is drawn again from the new facing, over the
            // sprite (explore.pas, lines 393, 402, 411). A forward step
            // redraws after ResolveMovement (eclvm.pas:GameLoop, line
            // 2135).
            encounterHandler.MonsterDisplay.ViewRedrawn();
        }
        // explore.pas:ResolveMovement, lines 539-543, frees the portrait
        // slots at the end of each main-loop step (eclvm.pas:GameLoop,
        // line 2132), which the port does there too (FreeStepPortraits).
        // PORT DEFECT: the port also frees them as every map command
        // starts (turns, Area, Search, Look, Encamp), where the source
        // keeps them.
        portraits.Reset();
        switch (action)
        {
            case ExplorationAction.MoveForward:
                // explore.pas:MapMainMenu, lines 383-386: MoveForward's
                // leave-map check, then the position line, before the
                // menu ends.
                worldMemory.WriteWord(
                    KrynnZone1Registers.LeaveMap,
                    Map.CheckLeaveMap() ? (ushort)1 : (ushort)0);
                PrintPositionAndTime();
                // Lines 384-386 end the menu; lines 464-467.
                EndMainMenu();
                // eclvm.pas:GameLoop, lines 2126-2142.
                RunGameLoopStep(overland: false);
                return;
            case ExplorationAction.TurnLeft:
                // explore.pas, lines 397-405: with the step sound.
                Turn(ExplorationInput.Left, sound: true);
                return;
            case ExplorationAction.TurnRight:
                // explore.pas, lines 406-414: with the step sound.
                Turn(ExplorationInput.Right, sound: true);
                return;
            case ExplorationAction.TurnAround:
                // explore.pas, lines 389-396: no sound.
                Turn(ExplorationInput.Down, sound: false);
                return;
            case ExplorationAction.ToggleAutomap:
                ToggleAutomap();
                return;
            case ExplorationAction.ToggleSearch:
                // explore.pas:MapMainMenu, lines 358-361: searchFlags xor
                // 1, then PrintPositionAndTime, whose suffix shows the
                // new search state (charhlp.pas:1594-1595). The menu
                // stays up.
                Searching = movement.ToggleSearch();
                SynchronizeSearchFlag();
                SynchronizeWorldState();
                PrintPositionAndTime();
                Status = Searching
                    ? "Searching while moving."
                    : "Searching stopped.";
                return;
            default:
                throw new ArgumentOutOfRangeException(
                    nameof(action),
                    action,
                    "Unknown exploration action.");
        }
    }

    /// <summary>
    /// eclvm.pas:EclCombat, lines 982-987 and 1000-1005: after a fight on
    /// the overland the map picture (121) is loaded and the noncombat
    /// interface redraws it under the row divider with the party cursor.
    /// </summary>
    private void ShowOverlandMapPicture()
    {
        if (pictureLoader is null)
        {
            return;
        }
        try
        {
            ScenePicture = pictureLoader(
                ExplorationEclEventHandler.OverlandMapPictureId);
        }
        catch (KeyNotFoundException)
        {
            return;
        }
        ScenePictureId = ExplorationEclEventHandler.OverlandMapPictureId;
        ScenePictureFrame = 0;
        nextScenePictureFrame = 0;
        ViewFrameVisible = false;
        PositionAndTime = null;
    }

    /// <summary>
    /// An overland step: the end of explore.pas:MapMainMenu's Exit menu
    /// (lines 446-458), whose direction key sets mapState.facing, then
    /// eclvm.pas:GameLoop's step (lines 2126-2142; RunGameLoopStep). A key
    /// that is not a direction keeps the facing.
    /// </summary>
    public void ExecuteOverland(ExplorationInput input)
    {
        if (overland is null ||
            AwaitingEclInput ||
            PartyDefeated)
        {
            return;
        }
        // An overland step starts from the redrawn map and its row
        // divider (mapview.pas:DisplayMapView, lines 93-95).
        ViewFrameVisible = false;
        PositionAndTime = null;
        // explore.pas, lines 446-455: the facing is set before the menu
        // ends, so vmRun sees it.
        if (OverlandDirection(input) is { } facing)
        {
            overland.AssignFacing(facing);
            Map.SetFacing(facing switch
            {
                OverlandFacing.East => MapFacing.East,
                OverlandFacing.SouthEast or
                    OverlandFacing.South or
                    OverlandFacing.SouthWest => MapFacing.South,
                OverlandFacing.West => MapFacing.West,
                _ => MapFacing.North,
            });
            SynchronizeWorldState();
        }
        // Lines 464-467.
        EndMainMenu();
        RunGameLoopStep(overland: true);
    }

    private static OverlandFacing? OverlandDirection(
        ExplorationInput input) =>
        input switch
        {
            ExplorationInput.Up => OverlandFacing.North,
            ExplorationInput.PageUp => OverlandFacing.NorthEast,
            ExplorationInput.Right => OverlandFacing.East,
            ExplorationInput.PageDown => OverlandFacing.SouthEast,
            ExplorationInput.Down => OverlandFacing.South,
            ExplorationInput.End => OverlandFacing.SouthWest,
            ExplorationInput.Left => OverlandFacing.West,
            ExplorationInput.Home => OverlandFacing.NorthWest,
            _ => null,
        };

    /// <summary>
    /// Whether a forward or overland step's vmRun paused for input and
    /// has since ended, so the rest of eclvm.pas:GameLoop's pass (lines
    /// 2128-2142: ResolveMovement, the redraw and step sound, and
    /// searchLocation) is still to run. The host calls
    /// <see cref="ContinueGameLoopStep"/> before it shows the map menu
    /// again.
    /// </summary>
    public bool GameLoopStepPending =>
        gameLoopStepPending && !AwaitingEclInput;

    /// <summary>
    /// eclvm.pas:GameLoop, lines 2126-2142, after a step ended the map
    /// menu: vmRun (unless the party is defeated), then NewEclDone when it
    /// reached NEW ECL, or else the rest of the step
    /// (<see cref="ContinueGameLoopStep"/>). A vmRun pause leaves the rest
    /// pending until its script has ended.
    /// </summary>
    private void RunGameLoopStep(bool overland)
    {
        gameLoopStepPending = true;
        overlandStep = overland;
        stepNewEcl = false;
        if (sceneScript is null || PartyDefeated)
        {
            ContinueGameLoopStep();
            return;
        }
        BeginEclRun();
        var messages = new List<string>();
        try
        {
            scripts.Run(new(
                sceneScript,
                EclEntryPoint.VmRun,
                worldMemory));
            ApplyEclResults(messages);
            // Lines 2128-2129: NewEclDone.
            RunNewScriptTransitions(messages);
        }
        catch (EclInteractionRequiredException interaction)
        {
            EnterInteraction(interaction, messages);
            return;
        }
        catch (Exception exception) when (IsEclFailure(exception))
        {
            gameLoopStepPending = false;
            SceneText = string.Join(" ", messages);
            Status = exception.Message;
            return;
        }
        SceneText = string.Join(" ", messages);
        ContinueGameLoopStep();
    }

    /// <summary>
    /// The rest of eclvm.pas:GameLoop's pass once the step's vmRun has
    /// ended (lines 2128-2142): nothing more after a NEW ECL or a defeat;
    /// otherwise zone0^.prevX/prevY take the map position, ResolveMovement
    /// runs, and then (once any Locked. menu is answered) the view is
    /// redrawn, the step sound plays when the position changed, and the
    /// searchLocation entry runs.
    /// </summary>
    public void ContinueGameLoopStep()
    {
        if (!gameLoopStepPending || AwaitingEclInput)
        {
            return;
        }
        gameLoopStepPending = false;
        // Line 2128: NewEclDone ran instead; line 2143: the loop ends on
        // a defeat.
        if (stepNewEcl || PartyDefeated)
        {
            return;
        }
        // Lines 2130-2131.
        WritePreviousPosition(Map.X, Map.Y);
        if (overlandStep)
        {
            ResolveOverlandMovement();
            FreeStepPortraits();
            FinishGameLoopStep();
            return;
        }
        if (Move(null))
        {
            FreeStepPortraits();
            FinishGameLoopStep();
        }
    }

    // explore.pas:ResolveMovement, lines 539-543: the portrait slots are
    // freed as it ends, before searchLocation (eclvm.pas:2140).
    // Unimplemented: FreeAnimation(bigAnim) (line 539).
    private void FreeStepPortraits() => portraits.Reset();

    // zone0^.prevX ($1E0) and prevY ($1E2), types.pas:487-489.
    private void WritePreviousPosition(int x, int y)
    {
        worldMemory.WriteWord(
            KrynnZone0Registers.PreviousX,
            unchecked((ushort)x));
        worldMemory.WriteWord(
            KrynnZone0Registers.PreviousY,
            unchecked((ushort)y));
    }

    /// <summary>
    /// explore.pas:ResolveMovement for OVERLAND (lines 527-530): unless
    /// moveLocked is 255, MovePartyWilderness (lines 284-307) moves the
    /// party in its facing and PrintPositionAndTime prints nothing
    /// (charhlp.pas:1571). moveLocked stays 255 (the map menu clears it,
    /// explore.pas:324).
    /// </summary>
    private void ResolveOverlandMovement()
    {
        if (overland is null ||
            ExplorationMovementPolicy.IsMoveLock(movementLock))
        {
            Status = "No movement.";
            SynchronizeWorldState();
            return;
        }
        var move = movement.MoveWilderness();
        // explore.pas, lines 294-295: MovePartyWilderness stores the
        // overland position it leaves in prevX/prevY.
        WritePreviousPosition(move.PreviousX, move.PreviousY);
        Status = move.Moved
            ? $"Moved to {move.X},{move.Y}."
            : "No movement.";
        SynchronizeWorldState();
    }

    /// <summary>
    /// eclvm.pas:GameLoop, lines 2135-2142: DisplayMapView, the step sound
    /// when mapState differs from zone0^.prevX/prevY, then the
    /// searchLocation entry (and NewEclDone).
    /// </summary>
    // SOURCE DEFECT: eclvm.pas:2130-2137 with explore.pas:294-295. On the
    // overland, MovePartyWilderness overwrites prevX/prevY with the
    // overland position it left, so line 2136 compares the 3D map's
    // mapState with that: the step sound plays whenever they differ,
    // whether or not the party moved (also at the map's edge), and never
    // with moveLocked 255. The port compares the same values.
    private void FinishGameLoopStep()
    {
        // Line 2135: the view is drawn again, over the sprite.
        encounterHandler.MonsterDisplay.ViewRedrawn();
        if (Map.X != worldMemory.ReadWord(KrynnZone0Registers.PreviousX) ||
            Map.Y != worldMemory.ReadWord(KrynnZone0Registers.PreviousY))
        {
            // Lines 2136-2137: soundIds[6].
            soundCommand?.Invoke(KrynnSoundCommands.Step);
        }
        if (sceneScript is null || PartyDefeated)
        {
            return;
        }
        // Lines 2140-2142.
        BeginEclRun();
        var messages = new List<string>();
        try
        {
            scripts.Run(new(
                sceneScript,
                EclEntryPoint.SearchLocation,
                worldMemory));
            ApplyEclResults(messages);
            RunNewScriptTransitions(messages);
        }
        catch (EclInteractionRequiredException interaction)
        {
            EnterInteraction(interaction, messages);
            return;
        }
        catch (Exception exception) when (IsEclFailure(exception))
        {
            SceneText = string.Join(" ", messages.Concat(Ecl.Messages));
            Status = exception.Message;
            return;
        }
        if (messages.Count > 0)
        {
            // After what the step's vmRun printed.
            var text = string.Join(" ", messages);
            SceneText = SceneText.Length == 0
                ? text
                : $"{SceneText} {text}";
        }
    }

    /// <summary>
    /// Holds the scene on a script prompt: applies the script's results,
    /// remembers the interaction and sets the prompt status.
    /// The scene text is <paramref name="messages"/>, plus the current
    /// script messages when <paramref name="includeEclMessages"/> is set.
    /// </summary>
    private void EnterInteraction(
        EclInteractionRequiredException interaction,
        List<string> messages,
        bool includeEclMessages = false)
    {
        enteringInteraction = true;
        ApplyEclResults(
            messages,
            interaction.EclEvent.Kind == EclEventKind.Damage);
        enteringInteraction = false;
        pendingInteraction = interaction;
        ResetInteractionInput();
        SceneText = string.Join(
            " ",
            includeEclMessages
                ? messages.Concat(Ecl.Messages)
                : messages);
        Status = InteractionKind == EclEventKind.Print
            ? "Press any key to continue."
            : $"ECL prompt: {InteractionTitle}";
    }

    /// <summary>
    /// The failures a script run reports to the player as a status message
    /// instead of propagating.
    /// </summary>
    private static bool IsEclFailure(Exception exception) =>
        exception is NotSupportedException or
            InvalidDataException or
            KeyNotFoundException or
            InvalidOperationException;

    /// <summary>
    /// One key in the locked-door menu of explore.pas:ResolveMovement
    /// (lines 480-521). When the key ends the menu the chosen action runs
    /// (Bash, Pick, Knock), the party steps through when it opened the
    /// barrier (lines 532-533), and the position line is printed (line
    /// 535). A Pick, held barrier or not, closes the Pick choice (lines
    /// 173, 518); a too-weak member at a held barrier closes Bash (lines
    /// 119, 127). Exit, Escape and Space do nothing but print.
    /// </summary>
    public LockedDoorMenuResult HandleLockedDoorKey(MenuKey key) =>
        ResolveLockedDoor(LockedDoorMenu.HandleKey(key));

    /// <summary>A click in the locked-door menu; see <see cref="HandleLockedDoorKey"/>.</summary>
    public LockedDoorMenuResult HandleLockedDoorClick(int column, int row) =>
        ResolveLockedDoor(LockedDoorMenu.HandleClick(column, row));

    private LockedDoorMenuResult ResolveLockedDoor(LockedDoorMenuResult result)
    {
        if (!result.Ended)
        {
            return result;
        }
        if (result.Action is { } action)
        {
            if (Move(action))
            {
                FreeStepPortraits();
                FinishGameLoopStep();
            }
        }
        else
        {
            PrintPositionAndTime();
            Status = "Locked.";
            // eclvm.pas:GameLoop, lines 2135-2142 follow ResolveMovement.
            FreeStepPortraits();
            FinishGameLoopStep();
        }
        return result;
    }

    /// <summary>
    /// explore.pas:ResolveMovement in VIEW_3D (lines 477-537): with
    /// moveLocked 255 nothing but moveLocked := 0; an open barrier steps;
    /// a locked or held one shows the Locked. menu, and
    /// <paramref name="doorAction"/> is its answer; a step through runs
    /// MovePartyForward3D (lines 262-282, with its own step sound); then
    /// PrintPositionAndTime.
    /// </summary>
    /// <returns>
    /// Whether ResolveMovement has ended, so GameLoop goes on (lines
    /// 2135-2142); false while the Locked. menu waits or after a failure.
    /// </returns>
    private bool Move(DoorAction? doorAction)
    {
        BeginEclRun();
        ExplorationLoopResult result;
        // explore.pas:ResolveMovement, lines 481 and 535-537: with
        // moveLocked 255 the step is skipped and nothing is printed.
        var lockedByScript =
            ExplorationMovementPolicy.IsMoveLock(movementLock);
        try
        {
            result = coordinator.Resolve(
                party,
                movementLock,
                bashAllowed: doorOpen[0],
                pickAllowed: doorOpen[1],
                knockAllowed: doorOpen[2],
                Searching,
                doorAction: doorAction);
        }
        catch (Exception exception) when (
            exception is NotSupportedException or
                InvalidDataException or
                KeyNotFoundException)
        {
            Status = exception.Message;
            return false;
        }
        movementLock = result.MovementLock;
        SynchronizeWorldState();
        lastDisposition = result.Movement.Disposition;
        if (doorAction == DoorAction.Bash &&
            result.Door is { ClearsBashChoice: true })
        {
            // explore.pas:BashDoor, lines 119 and 127.
            doorOpen[0] = false;
        }
        if (doorAction == DoorAction.Pick)
        {
            // explore.pas:PickLock, line 173, and ResolveMovement, line
            // 518 at a held barrier.
            doorOpen[1] = false;
        }
        if (result.Move is { Moved: true })
        {
            // explore.pas:MovePartyForward3D, line 266: the step sound;
            // line 275: every door choice open again.
            soundCommand?.Invoke(KrynnSoundCommands.Step);
            Array.Fill(doorOpen, true);
        }
        if (doorAction is null &&
            lastDisposition == MovementDisposition.LockedDoor &&
            result.Movement.DoorOptions is { } options &&
            LockedDoorMenu.Begin(options, result.Movement.BarrierType))
        {
            // explore.pas:ResolveMovement, lines 493-494 and 514-515: the
            // menu is up; the position line follows its answer (line
            // 535, HandleLockedDoorKey).
            Status = string.Empty;
            return false;
        }
        if (!lockedByScript)
        {
            // explore.pas:ResolveMovement, line 535, after the step or
            // the barrier.
            PrintPositionAndTime();
        }
        Status = result switch
        {
            { Door.Opened: true } => "The barrier opens.",
            _ when lastDisposition == MovementDisposition.LockedDoor =>
                // Only Exit was left (lines 491-492, 512-513:
                // ChangeBarrierImpassable, which changes nothing), or the
                // chosen action did not open the barrier.
                "Locked.",
            _ when lastDisposition == MovementDisposition.Locked =>
                "The way is blocked.",
            { Move: { Moved: true } move } => move.Event == 0
                ? $"Moved to {move.X},{move.Y}."
                : $"Event {move.Event} at {move.X},{move.Y}.",
            _ => "No movement.",
        };
        return true;
    }

    private void ResetInteractionInput()
    {
        // eclvm.pas:EclParlay, lines 1428-1433 and EclEncounter, lines
        // 1273-1314 do not reset GDVars.horizontalChoice, so PARLAY's and
        // each ENCOUNTER pass's highlight starts on the option the last
        // horizontal menu left (for a later ENCOUNTER pass, the one just
        // answered), or on the first when that is past the menu's options
        // (menucore.pas, lines 209-210). The other menus start on the
        // first.
        var sharedOptionCount = InteractionKind switch
        {
            EclEventKind.Parlay => EclParlayMenu.AttitudeCount,
            EclEventKind.EncounterMenu => EncounterMenuOptionCount,
            _ => 0,
        };
        InteractionSelection =
            horizontalChoice.Value < sharedOptionCount
                ? horizontalChoice.Value
                : 0;
        InteractionInput = string.Empty;
    }

    /// <summary>
    /// GDVars.horizontalChoice less one: the option the last bottom-row
    /// menu left highlighted, shared by every MenuHorizontal call
    /// (menucore.pas, lines 209-220 and 401-409).
    /// </summary>
    public int SharedHorizontalChoice => horizontalChoice.Value;

    private readonly SharedHorizontalChoice horizontalChoice = new();

    /// <summary>GDVars.extendedMode, shared by the map menu and the movement service.</summary>
    private readonly ExplorationMenuState menuState = new();

    /// <summary>
    /// explore.pas:MapMainMenu (lines 309-468), sharing this session's
    /// horizontalChoice and extendedMode. Start each call with
    /// <see cref="BeginMapMenu"/>.
    /// </summary>
    public MapMainMenuSession MapMenu { get; }

    /// <summary>
    /// The <c>Locked. </c> menu of explore.pas:ResolveMovement (lines
    /// 480-521), up after a 3D step into a locked (type 2) or held (type
    /// 3) barrier while it offers more than Exit. Answer it with
    /// <see cref="HandleLockedDoorKey"/>; the map menu waits until then.
    /// </summary>
    public LockedDoorMenuSession LockedDoorMenu { get; }

    /// <summary>
    /// explore.pas:MapMainMenu, lines 464-467: once the player's command
    /// ends the main menu, the message window (column 1, row 17 to column
    /// 38, row 22) is cleared if PRINT, VERTICAL MENU or ENCOUNTER wrote it
    /// since the last clear (bottomClear 0); otherwise it keeps what it
    /// shows.
    /// </summary>
    // zone0^.prevEcl := curEclId (eclvm.pas, lines 2033, 2093 and 2106).
    private void StoreCurrentEclId() =>
        worldMemory.WriteWord(
            KrynnZone0Registers.PreviousEcl,
            Ecl.CurrentEclId);

    private void EndMainMenu()
    {
        // eclvm.pas:GameLoop, lines 2105-2106.
        StoreCurrentEclId();
        // eclvm.pas:GameLoop, lines 2104 and 2124: the character current
        // when the main menu ends is the saved one.
        partyHandler.SavedCharacter.Save();
        if (Ecl.BottomClear)
        {
            return;
        }
        ClearMessageWindow();
        Ecl.BottomClear = true;
    }

    // Border.ClearBox(1, 17, 38, 22) (explore.pas, line 465).
    private void ClearMessageWindow()
    {
        ClearCarriedLines();
        SceneText = string.Empty;
    }

    private void ClearCarriedLines()
    {
        windowCarry.Clear();
        carriedLinesShown.Clear();
    }

    /// <summary>
    /// Starts a script run: the message pager starts empty, and the window
    /// shows the lines carried from earlier runs ahead of this run's text.
    /// </summary>
    private void BeginEclRun()
    {
        Ecl.Reset();
        carriedLinesShown.Clear();
        carriedLinesShown.AddRange(windowCarry);
    }

    /// <summary>
    /// The damage lines typed into the message window since it was last
    /// cleared (eclmenu.pas:EclInflictDamage, line 1144, which leaves
    /// bottomClear as it is), with the text printed above them, so a later
    /// run's text follows them. Text of a run without damage is not
    /// carried: the pager holds it.
    /// </summary>
    private readonly List<string> windowCarry = [];

    // The carried lines shown ahead of the current run's text.
    private readonly List<string> carriedLinesShown = [];

    private TextWindowPager? damagePager;
    private string damagePagerText = string.Empty;

    // eclmenu.pas:EclInflictDamage, lines 1137-1141: a line that finds the message window full waits for Enter and starts
    // a new window, so a DAMAGE step's text is read in pages of six rows.
    private TextWindowPager? DamagePages()
    {
        if (InteractionKind != EclEventKind.Damage)
        {
            return null;
        }
        if (damagePager is null || damagePagerText != Window)
        {
            damagePagerText = Window;
            damagePager = new(38, 6);
            damagePager.Write(damagePagerText);
        }
        return damagePager;
    }

    // The message window: the carried lines, then this run's text.
    private string Window =>
        (carriedLinesShown.Count == 0
            ? sceneText
            : string.Join(
                " ",
                carriedLinesShown.Append(sceneText)
                    .Where(text => text.Length > 0)))
        // A damage line's "\n" starts its row, with no blank row or trailing space before it.
        .Replace(" \n", "\n")
        .TrimStart('\n');

    // Both ENCOUNTER menus have four options (eclvm.pas, lines 1310-1313).
    private const int EncounterMenuOptionCount = 4;

    private bool RunCampEntryPoint(
        EclEntryPoint entryPoint,
        bool enteredFromCamp)
    {
        BeginEclRun();
        var messages = new List<string>();
        try
        {
            scripts.Run(new(
                sceneScript!,
                entryPoint,
                worldMemory));
            ApplyEclResults(messages);
            RunNewScriptTransitions(messages);
        }
        catch (EclInteractionRequiredException interaction)
        {
            EnterInteraction(interaction, messages);
            return false;
        }
        catch (Exception exception) when (IsEclFailure(exception))
        {
            campEntryPending = false;
            Status = exception.Message;
            SceneText = string.Join(
                " ",
                messages);
            EndCampAfterInterruptedRun();
            return false;
        }

        SceneText = string.Join(" ", messages);
        EndCampAfterInterruptedRun();
        if (!enteredFromCamp)
        {
            campEntryPending = false;
            campEntryReady = true;
        }
        Status = enteredFromCamp
            ? "Camp interruption scene completed."
            : "Pre-camp check completed.";
        return true;
    }

    private void RunNewScriptTransitions(
        List<string> messages)
    {
        BeginNewScriptTransition();
        while (newScriptTransitionActive)
        {
            if (!newScriptTransitionActive ||
                newScriptEntryIndex >= NewScriptEntryPoints.Length)
            {
                // The block's last entry paused and has now ended without
                // a NEW ECL.
                CompleteNewScriptTransition();
                newScriptTransitionActive = false;
                newScriptEntryIndex = 0;
                newScriptTransitionCount = 0;
                return;
            }

            var entryPoint = NewScriptEntryPoints[
                newScriptEntryIndex++];
            if (entryPoint == EclEntryPoint.VmRun)
            {
                // eclvm.pas:NewEclDone, lines 2032-2033.
                StoreCurrentEclId();
                DisplayMapViewAfterNewEcl();
            }
            Ecl.Reset();
            scripts.Run(new(
                sceneScript!,
                entryPoint,
                worldMemory));
            ApplyEclResults(messages);
            BeginNewScriptTransition();
            if (newScriptEntryIndex >= NewScriptEntryPoints.Length &&
                Ecl.PendingScript is null)
            {
                CompleteNewScriptTransition();
                newScriptTransitionActive = false;
                newScriptEntryIndex = 0;
                newScriptTransitionCount = 0;
            }
        }
    }

    /// <summary>
    /// eclvm.pas:NewEclDone, lines 2042-2044: once the block's search
    /// script ends without a NEW ECL, the saved character is current
    /// again, whatever restoreChar holds.
    /// </summary>
    // Unimplemented: CharHlp.DisplayParty (line 2044) is presentation.
    private void CompleteNewScriptTransition()
    {
        partyHandler.SavedCharacter.Restore();
        // Line 2049: the interface state is remembered once the loop ends.
        SetPreviousLocationType(InterfaceState);
    }

    /// <summary>
    /// eclvm.pas:NewEclDone, lines 2034-2037: after the block's initial
    /// entry, the view is drawn again (mapview.pas:DisplayMapView) when
    /// the view's files are loaded and the party has not just left the 3D
    /// view, or when it stays in the 3D view.
    /// </summary>
    // The port's DisplayMapView is the one GameLoop line 2135 uses
    // (FinishGameLoopStep): the view drawn again over the sprite.
    private void DisplayMapViewAfterNewEcl()
    {
        if (InterfaceTransitionRules.NewEclDoneRedrawsView(
                PreviousLocationType,
                InterfaceState,
                filesLoaded))
        {
            encounterHandler.MonsterDisplay.ViewRedrawn();
        }
    }

    private static readonly EclEntryPoint[] NewScriptEntryPoints =
    [
        EclEntryPoint.InitialEntry,
        EclEntryPoint.VmRun,
        EclEntryPoint.SearchLocation,
    ];

    private void BeginNewScriptTransition()
    {
        var next = Ecl.PendingScript;
        if (next is null)
        {
            return;
        }
        // eclvm.pas:GameLoop, line 2128: a NEW ECL in the step's vmRun
        // skips ResolveMovement and searchLocation.
        stepNewEcl = true;

        sceneScript = next;
        // eclvm.pas:EclNewEcl, line 484: EclInit for the new script.
        InitializeEcl();
        // eclvm.pas:NewEclDone, line 2028: the step that left the map is
        // done with; the next block must not see it and leave again.
        worldMemory.WriteWord(KrynnZone1Registers.LeaveMap, 0);
        // eclvm.pas:NewEclDone, line 2029: each block's scripts start with
        // the current character saved.
        partyHandler.SavedCharacter.Save();
        newScriptEntryIndex = 0;
        newScriptTransitionActive = true;
        newScriptTransitionCount++;
        if (newScriptTransitionCount > 8)
        {
            throw new InvalidOperationException(
                "ECL script transitions exceeded the safety limit.");
        }
    }

    /// <summary>
    /// The picture, party and script-memory parts of eclmenu.pas:EclInit
    /// (lines 270-303): no portrait staged ($7EE1 := 255), the monster
    /// flags cleared, removeCharPending and charNameCleared cleared (lines
    /// 271-272), the rest-encounter words and anti-magic cleared, and,
    /// except while a saved game is being entered, the temporary words.
    /// </summary>
    // Unimplemented: EclInit's other resets (see the EclInit mapping row).
    private void InitializeEcl()
    {
        partyHandler.InitializeEcl();
        worldMemory.WriteWord(KrynnZone1Registers.PictureLoading, 255);
        encounterHandler.MonsterDisplay.ScriptStopped();
        // Lines 284-286: GBVM_REST_SAFE_TIME, GBVM_REST_INTERRUPT and
        // ANTI_MAGIC.
        worldMemory.WriteWord(0x7ED2, 0);
        worldMemory.WriteWord(0x7ED3, 0);
        worldMemory.WriteWord(KrynnZone0Registers.AntiMagic, 0);
        // Lines 296-303: GDVars.loadedSave stays set from a load until the
        // initial entry has run (eclvm.pas:GameLoop, line 2100).
        if (loopEntryPending && worldState is { IsRestored: true })
        {
            return;
        }
        for (ushort address = 0x4C00; address <= 0x4C1F; address++)
        {
            worldMemory.WriteWord(address, 0);
        }
        for (ushort address = 0x7F79; address <= 0x7F82; address++)
        {
            worldMemory.WriteWord(address, 0);
        }
    }

    /// <summary>
    /// The 3D sprite the encounter shows (portrait.pas:Show3DSprite), or
    /// null: the SPRIT frame for the monster's distance plus one. A frame
    /// the animation lacks draws nothing (line 236).
    /// </summary>
    public DaxSpriteFrame? MonsterSpriteFrame
    {
        get
        {
            var display = encounterHandler.MonsterDisplay;
            if (display.SpriteFrame is not { } frame ||
                display.SpriteId is not { } id ||
                spriteLoader is null ||
                overland is not null)
            {
                return null;
            }
            if (monsterSpriteId != id || monsterSpriteDisk != disk.Number)
            {
                monsterSpriteId = id;
                monsterSpriteDisk = disk.Number;
                try
                {
                    monsterSprite = spriteLoader(id);
                }
                catch (KeyNotFoundException)
                {
                    // portrait.pas:LoadAnimation, lines 131-134: "PIC not
                    // found" and no animation.
                    monsterSprite = null;
                }
            }
            return monsterSprite is { } sprite &&
                frame <= sprite.Frames.Count
                    ? sprite.Frames[frame - 1]
                    : null;
        }
    }

    /// <summary>
    /// The view redraw and automap requests of DisplayMonster, SPRITE OFF,
    /// PICTURE 255 and COMBAT, applied before the run's ECL picture.
    /// </summary>
    // PORT DEFECT: the source draws as each command runs; the port applies
    // one run's requests in this order: view redraw, the ECL picture, then
    // a DisplayMonster close-up. The handler drops a close-up a later
    // PICTURE replaces, so the visible result is the same.
    private (byte? Picture, (byte Head, byte Body)? Portrait)
        ApplyMonsterViewRequests()
    {
        var (viewRedraw, automapOff, closeUp, portrait) =
            encounterHandler.MonsterDisplay.ConsumeRequests();
        if (automapOff)
        {
            // eclmenu.pas:DisplayMonster, lines 390-394.
            AutomapVisible = false;
        }
        if (viewRedraw && overland is null)
        {
            // mapview.pas:DisplayMapView draws the 3D view over the
            // picture box.
            ScenePicture = null;
            ScenePictureId = null;
            ScenePictureFrame = 0;
            nextScenePictureFrame = 0;
        }
        return (closeUp, portrait);
    }

    /// <summary>
    /// eclmenu.pas:DisplayPortrait (lines 370-377): loads the slots, then
    /// draws the head at 3,3 and the body below it over the view box. The
    /// slots are drawn as they are after loading, so a 255 id draws the
    /// slot's earlier picture.
    /// </summary>
    // Unimplemented: line 371's pictureDrawn := 0, which only gates the
    // menus' portrait animation (eclvm.pas:EclHMenu, line 679); the port
    // does not animate menus.
    private void ShowPortrait((byte Head, byte Body) portrait)
    {
        if (portraits.Load(
                portrait.Head,
                portrait.Body,
                headLoader,
                bodyLoader))
        {
            // PORT DEFECT: portrait.pas:LoadPortraitBufs, lines 207 and
            // 214 show the message in yellow and wait for a key
            // (textrend.pas:displayAndPause); the port reports it in the
            // status line and goes on.
            Status = EclPortraitSlots.NotFoundMessage;
        }
        ScenePicture = null;
        ScenePictureId = null;
        ScenePictureFrame = 0;
        nextScenePictureFrame = 0;
        PortraitHead = portraits.Head;
        PortraitBody = portraits.Body;
        PortraitShown = true;
    }

    private void ShowMonsterCloseUp(
        (byte? Picture, (byte Head, byte Body)? Portrait) closeUp)
    {
        // DECIDED: user override. eclmenu.pas:DisplayMonster draws the
        // sprite (line 405) and then the close-up (lines 415-423) with no
        // wait; the sprite is seen only while the picture loads from disk.
        // The port holds it for a moment.
        if ((closeUp.Picture is not null || closeUp.Portrait is not null) &&
            MonsterSpriteFrame is not null)
        {
            CloseUpHeld = true;
        }
        if (closeUp.Portrait is { } portrait)
        {
            // eclmenu.pas:DisplayMonster, lines 419-423.
            ShowPortrait(portrait);
            return;
        }
        if (closeUp.Picture is not { } pictureId || pictureLoader is null)
        {
            return;
        }
        // eclmenu.pas:DisplayMonster, lines 416-418: the first frame of
        // PIC pictureId at 3,3.
        // PORT DEFECT: the exploration picture loader reads ids from 112
        // up from BIGPIC; the source always loads PIC here.
        try
        {
            ScenePicture = pictureLoader(pictureId);
            ScenePictureId = pictureId;
        }
        catch (KeyNotFoundException)
        {
            ScenePicture = null;
            ScenePictureId = null;
        }
        ScenePictureFrame = 0;
        nextScenePictureFrame = 0;
    }

    private void ApplyEclResults(
        List<string> messages,
        bool damagePause = false)
    {
        var closeUp = ApplyMonsterViewRequests();
        movementLock = unchecked((byte)worldMemory.ReadWord(
            KrynnZone1Registers.MoveLocked));
        var searching = (worldMemory.ReadWord(
            KrynnZone1Registers.SearchFlags) & 1) != 0;
        if (search.IsSearching != searching)
        {
            search.ToggleSearch();
        }
        Searching = searching;
        if (Ecl.WindowCleared)
        {
            // PRINTCLEAR or VERTICAL MENU cleared the window (eclvm.pas,
            // lines 424 and 630).
            // PORT DEFECT: the clear also drops only the earlier steps'
            // lines; this run's damage lines before it stay in the text.
            ClearCarriedLines();
        }
        var damageLines = partyHandler.ConsumeDamageApplications()
            .Select(application => application.Message)
            .OfType<string>()
            .ToList();
        // A run stops at DAMAGE, so its printed text was typed before the
        // damage lines.
        messages.AddRange(Ecl.Messages);
        // eclmenu.pas:EclInflictDamage, line 1143: column 38 starts every damage line on a row of its own.
        if (damageLines.Count > 0)
        {
            var block = string.Join("\n", damageLines);
            messages.Add("\n" + block);
        }
        // eclmenu.pas:EclInflictDamage, line 1144 types into the window
        // without touching bottomClear, so the lines, and the text above
        // them, stay there until the window is next cleared.
        // The text stays even when the damage hit nobody.
        if (damagePause || damageLines.Count > 0)
        {
            windowCarry.AddRange(Ecl.Messages);
            windowCarry.AddRange(damageLines.Select(line => "\n" + line));
        }
        if (Ecl.PendingMap is { } map)
        {
            Map.LoadMap(map);
            Status = "A new scene map loaded.";
        }
        if (Ecl.CampProgramRequested)
        {
            campEntryPending = false;
            campEntryReady = true;
        }
        if (Ecl.MainMenuProgramRequested)
        {
            mainMenuEntryReady = true;
        }
        if (Ecl.PendingViewFrame is { } viewFrame)
        {
            ViewFrameVisible = viewFrame;
            if (!viewFrame)
            {
                PositionAndTime = null;
            }
        }
        if (Ecl.PendingClearBox is not null)
        {
            // eclvm.pas:EclClearBox, line 1626.
            enteringLoop = false;
        }
        if (Ecl.PendingClearBox is { } clearBox &&
            ViewFrameVisible)
        {
            PositionAndTime = clearBox.View3D
                ? PositionAndTimeLine.Format(
                    Map.X,
                    Map.Y,
                    (byte)Map.Facing,
                    clearBox.FacingOffset,
                    view3d: true,
                    clearBox.AreaLocked,
                    clock[GameClockUnit.Hour],
                    clock[GameClockUnit.TenMinutes] * 10 +
                        clock[GameClockUnit.Minute],
                    clearBox.Searching
                        ? PositionAndTimeSuffix.Search
                        : PositionAndTimeSuffix.None)
                : null;
        }
        if (Ecl.PendingPortrait is { } eclPortrait)
        {
            // eclvm.pas:EclPicture, lines 363-364.
            ShowPortrait(eclPortrait);
        }
        else if (Ecl.PendingPicture is { } picture)
        {
            ScenePicture = picture;
            ScenePictureId = Ecl.PendingPictureId;
            ScenePictureFrame = 0;
            nextScenePictureFrame = 0;
        }
        else if (Ecl.ClearPicture)
        {
            ScenePicture = null;
            ScenePictureId = null;
            ScenePictureFrame = 0;
            nextScenePictureFrame = 0;
        }
        ShowMonsterCloseUp(closeUp);
        for (var advance = 0;
             advance < Ecl.PendingPictureFrameAdvances;
             advance++)
        {
            if (ScenePicture is null ||
                ScenePicture.Frames.Count == 0)
            {
                break;
            }
            ScenePictureFrame = nextScenePictureFrame;
            nextScenePictureFrame =
                (nextScenePictureFrame + 1) %
                ScenePicture.Frames.Count;
        }
        foreach (var (slot, definition) in Ecl.WallSetChanges)
        {
            wallSets[slot - 1] = definition;
            wallSymbols[slot - 1] =
                definition is not null && symbolLoader is not null
                    ? symbolLoader(
                        checked((byte)definition.SymbolSetId))
                    : null;
        }
        RecordWallSlots();
        SynchronizeWorldState();
    }

    // The save keeps these, and RestoreWallSets reloads from them.
    private void RecordWallSlots()
    {
        if (worldState is null || Ecl.WallSlotRecords.Count == 0)
        {
            return;
        }
        var ids = worldState.WallIds.ToArray();
        var slots = worldState.WallSlots.ToArray();
        foreach (var (slot, record) in Ecl.WallSlotRecords)
        {
            (ids[slot - 1], slots[slot - 1]) = record;
        }
        worldState.ReplaceWallSlots(ids, slots);
    }

    /// <summary>Whether the party has stood in a cell of the current map.</summary>
    public bool IsExplored(int x, int y) =>
        explored.Contains(MapId, x, y);

    /// <summary>
    /// Null when a side of a current map cell is no secret door, else
    /// whether the party knows of it.
    /// </summary>
    public bool? SecretDoorAt(int x, int y, MapFacing facing) =>
        SecretDoors.Find(MapId, x, y, facing) is { } door
            ? explored.IsDoorRevealed(MapId, x, y, facing) || CheckPassed(door)
            : null;

    /// <summary>Whether a side of a current map cell leaves the area.</summary>
    public bool IsAreaExit(int x, int y, MapFacing facing) =>
        AreaExits.Contains(MapId, x, y, facing);

    /// <summary>Whether a cell side of the current map has stairs.</summary>
    public bool IsStairs(int x, int y, MapFacing facing) =>
        AreaExits.IsStairs(
            MapId, x, y, facing, Map.GetWallType(x, y, facing));

    private bool CheckPassed(SecretDoor door) =>
        (worldMemory.ReadWord(door.Flag) & door.Mask) != 0;

    // A step goes the way the party faces, so it also reveals a secret door
    // crossed from either side.
    private void MarkStep()
    {
        MarkExplored();
        var (dx, dy) = Map.Facing switch
        {
            MapFacing.North => (0, -1),
            MapFacing.East => (1, 0),
            MapFacing.South => (0, 1),
            _ => (-1, 0),
        };
        var fromX = (Map.X - dx) & 15;
        var fromY = (Map.Y - dy) & 15;
        var back = (MapFacing)(((int)Map.Facing + 4) & 7);
        var crossed =
            SecretDoors.Find(MapId, fromX, fromY, Map.Facing) ??
            SecretDoors.Find(MapId, Map.X, Map.Y, back);
        if (crossed is null)
        {
            return;
        }

        // Both sides of the door just crossed.
        foreach (var door in SecretDoors.All.Where(door =>
            door.MapId == MapId &&
            door.Flag == crossed.Flag &&
            door.Mask == crossed.Mask &&
            ((door.X == fromX && door.Y == fromY) ||
             (door.X == Map.X && door.Y == Map.Y))))
        {
            explored.RevealDoor(MapId, door.X, door.Y, door.Facing);
        }
    }

    // Keeps a passed check even if the script later reuses its variable.
    private void RevealPassedDoors()
    {
        foreach (var door in SecretDoors.All.Where(
            door => door.MapId == MapId && CheckPassed(door)))
        {
            explored.RevealDoor(MapId, door.X, door.Y, door.Facing);
        }
    }

    // Zone 0's map id, which LOAD FILES writes (eclvm.pas:507).
    private byte MapId =>
        (byte)worldMemory.ReadWord(KrynnZone0Registers.MapId);

    private void MarkExplored() => explored.Mark(MapId, Map.X, Map.Y);

    public void SynchronizeWorldState()
    {
        // A script can put the party in a cell without a step. It is marked
        // only when no prompt is open, so that a position the script is
        // still setting up is not.
        if (overland is null && !AwaitingEclInput && !enteringInteraction)
        {
            MarkExplored();
            RevealPassedDoors();
        }
        if (worldState is null)
        {
            return;
        }
        worldState.MapX = checked((sbyte)Map.X);
        worldState.MapY = checked((sbyte)Map.Y);
        worldState.Facing = overland is not null
            ? checked((byte)overland.Facing)
            : checked((byte)Map.Facing);
        worldState.WallAhead = Map.WallAhead;
        worldState.MapEvent = Map.Event;
        worldState.SetMoveLocked(movementLock);
        worldState.CurrentDisk = disk.Number;
    }

    private void SynchronizeSearchFlag()
    {
        var flags = worldMemory.ReadWord(
            KrynnZone1Registers.SearchFlags);
        worldMemory.WriteWord(
            KrynnZone1Registers.SearchFlags,
            checked((ushort)(
                (flags & 0xFFFE) |
                (Searching ? 1 : 0))));
    }

    private void RestoreWallSets(
        KrynnWorldState world,
        Func<byte, WallSetDefinition>? loader)
    {
        if (loader is null)
        {
            return;
        }
        var ids = world.WallIds;
        var slots = world.WallSlots;
        for (var index = 0;
             index < ids.Length;
             index++)
        {
            var id = ids[index];
            var slot = slots[index];
            if (id <= 0 ||
                slot is < 1 or > 3)
            {
                continue;
            }
            if (id > byte.MaxValue)
            {
                throw new InvalidDataException(
                    $"Saved wall set ID {id} exceeds the DAX byte range.");
            }
            foreach (var (filled, definition) in
                     ExplorationEclEventHandler.ExpandWallSet(
                         loader(checked((byte)id)),
                         slot))
            {
                wallSets[filled - 1] = definition;
                wallSymbols[filled - 1] =
                    symbolLoader is null
                        ? null
                        : symbolLoader(
                            checked((byte)definition.SymbolSetId));
            }
        }
    }
}
