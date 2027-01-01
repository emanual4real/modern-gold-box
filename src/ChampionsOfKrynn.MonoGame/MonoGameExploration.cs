using ModernGoldBox.MonoGame;
using Krynn.Presentation;
using ChampionsOfKrynn.Presentation.Characters;
using ChampionsOfKrynn.Formats.World;
using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Exploration;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Formats.Maps;
using ChampionsOfKrynn.Formats.Presentation;
using ChampionsOfKrynn.Formats.Scripting;
using ChampionsOfKrynn.Presentation.Camp;
using ChampionsOfKrynn.Presentation.Exploration;
using ChampionsOfKrynn.Presentation.MainMenu;
using ChampionsOfKrynn.Presentation.Status;
using ChampionsOfKrynn.Presentation.Temple;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using ModernGoldBox.Core;
using ModernGoldBox.Presentation;

namespace ChampionsOfKrynn.MonoGame;

public sealed class MonoGameExploration
{
    private readonly ExplorationViewportService viewport = new();
    private readonly MonoGameFrameRenderer frameRenderer;
    private readonly TextWindowLayout textLayout = new();
    private readonly TextRevealState textReveal =
        new(33);
    private GraphicsDevice? graphics;
    private Texture2D? scenePicture;
    private DaxPicture? scenePictureSource;
    private Texture2D? portraitHeadTexture;
    private DaxPicture? portraitHeadSource;
    private Texture2D? portraitBodyTexture;
    private DaxPicture? portraitBodySource;
    private Texture2D? cursorTexture;
    private DaxPicture? cursorSource;
    private DaxPicture? commonWallSymbols;
    private Texture2D? commonWallAtlas;
    // gameinit.pas:211: 8x8 set 4, the automap symbols.
    private DaxPicture? automapSymbols;
    private Texture2D? automapAtlas;

    // The view inset's first cell. view3d.pas draws into the view buffer
    // from cell 2,2 (lines 118, 153-155, 207), and blit.pas:FlushView
    // (lines 814-822) copies that buffer one cell right and down.
    private const int ViewInsetColumn = 3;
    private const int ViewInsetRow = 3;
    private readonly DaxPicture?[] wallSymbolSources =
        new DaxPicture?[3];
    private readonly Texture2D?[] wallAtlases =
        new Texture2D?[3];
    private Texture2D? pixel;
    private ExplorationSession? session;
    private readonly InputEdgeTracker<Keys> input = new(MenuKeys.Repeats);
    private readonly CanvasPointer pointer = new();
    // A button still held from another screen's closing click is not a click here.
    private bool ignoreClick;
    // The parts of MenuCanvas the frame drew.
    private readonly List<(int X, int Y, int Width, int Height, bool Transparent)> menuRegions = [];
    private static readonly (int X, int Y, int Width, int Height, bool Transparent) BottomMenuRow = (0, 192, 320, 8, false);
    private IEclCreatureCatalog? creatureCatalog;
    private BaseItemCatalog? itemCatalog;
    private bool automatic;
    private Texture2D? monsterSpriteTexture;
    private DaxSpriteFrame? monsterSpriteSource;
    private Action<ushort>? soundCommand;
    private readonly PresentationPause automaticPause = new();
    private readonly PresentationPause closeUpPause = new();
    private const double CloseUpHoldSeconds = 0.5;
    private readonly PresentationPause timeMessagePause = new();

    public bool Started => session is not null;

    /// <summary>The canvas and font the shared map menu draws with.</summary>
    public IndexedCanvas? MenuCanvas { get; set; }

    public CanvasText? MenuText { get; set; }

    /// <summary>The parts of <see cref="MenuCanvas"/> the last frame drew.</summary>
    public IReadOnlyList<(int X, int Y, int Width, int Height, bool Transparent)> SharedMenuRegions => menuRegions;

    public bool ExitRequested { get; private set; }
    public bool CampRequested { get; private set; }

    /// <summary>
    /// The map menu chose Cast or View (explore.pas, lines 346-353): the
    /// host runs camp.pas:NoncombatCastMenu or viewchar.pas:ViewCharMenu
    /// over the map, then calls <see cref="ReturnToMapMenu"/>.
    /// </summary>
    public CampMapCommand? CampScreenRequest { get; private set; }
    public bool MainMenuRequested { get; private set; }
    public ushort TrainingMask => session?.TrainingMask ?? 0;
    public bool CombatRequested =>
        session?.InteractionKind == EclEventKind.Combat &&
        !session.ShopRequested &&
        !session.TempleRequested &&
        !session.PostCombatOnlyRequested;
    public bool PostCombatOnlyRequested =>
        session?.PostCombatOnlyRequested == true;
    public bool ShopRequested =>
        session?.ShopRequested == true;
    public bool TempleRequested =>
        session?.TempleRequested == true;
    public bool SceneCompleted =>
        session?.SceneCompleted == true;
    public bool PartyDefeated =>
        session?.PartyDefeated == true;
    public Party CombatParty =>
        session?.Party ??
        throw new InvalidOperationException("Exploration has not started.");
    public EclEncounterState CombatEncounter =>
        session?.Encounter ??
        throw new InvalidOperationException("Exploration has not started.");
    public ExplorationMapState CombatMapState =>
        session?.Map ??
        throw new InvalidOperationException("Exploration has not started.");
    public bool CombatOverland =>
        session?.IsOverland == true;
    public OverlandFacing CombatOverlandFacing =>
        session?.OverlandFacing ?? OverlandFacing.North;
    public IEclCreatureCatalog? CreatureCatalog => creatureCatalog;
    public BaseItemCatalog? ItemCatalog => itemCatalog;
    public byte CombatGameDelay =>
        session?.CombatGameDelay ?? 0;

    public Krynn.Core.Moons.IRobeMoonSource? RobeMoon => session?.RobeMoon;
    public (int First, int Second, int Third) TopJunctions =>
        session?.TopJunctions ?? (0, 0, 0);
    /// <summary>The game clock combat advances (combat.pas:373).</summary>
    public GameClock? Clock => session?.Clock;
    public (int First, int Second, int Third) AdvanceTopJunctions() =>
        session?.AdvanceTopJunctions() ?? (0, 0, 0);
    public byte CombatMorale =>
        (byte)Math.Min(
            session?.CombatMorale ?? 0,
            byte.MaxValue);
    public byte CombatMovementModifier =>
        session?.CombatMovementModifier ?? 0;
    public ZoneThac0Modifiers CombatThac0Modifiers =>
        session?.CombatThac0Modifiers ?? default;
    public bool CombatReviveZone =>
        session?.CombatReviveZone ?? false;
    public bool CombatDuel => session?.CombatDuel ?? false;
    public bool CombatAntiMagic => session?.CombatAntiMagic ?? false;
    public bool CombatWithholdsExperience =>
        session?.CombatWithholdsExperience ?? false;
    public PostCombatLoot? ConsumeCombatTreasure() =>
        session?.ConsumeCombatTreasure();
    public bool CombatSuppressesLootItems =>
        session?.CombatSuppressesLootItems ?? false;
    public void SetCombatGameDelay(byte value) =>
        session?.SetCombatGameDelay(value);
    public void SetCombatAttackedAlly(bool value) =>
        session?.SetCombatAttackedAlly(value);
    public DaxPicture? DungeonCombatTiles =>
        dungeonCombatTiles;
    public DaxPicture? WildernessCombatTiles =>
        wildernessCombatTiles;
    public DaxPicture? RandomCombatTiles =>
        randomCombatTiles;
    public MonoGameCombatSpriteResources? CombatSprites =>
        combatSprites;
    private DaxPicture? dungeonCombatTiles;
    private DaxPicture? wildernessCombatTiles;
    private DaxPicture? randomCombatTiles;
    private MonoGameCombatSpriteResources? combatSprites;

    // gameinit.pas:217-219 loads the three sky pictures once, with
    // LightMagenta transparent.
    private const byte SkyTransparentColor = 13;
    private readonly Dictionary<SkyPictureKind, Texture2D> skyTextures = [];
    private Func<byte, DaxPicture>? skyLoader;

    public MonoGameExploration(DaxPicture? borderSymbols = null)
    {
        frameRenderer = new(borderSymbols);
    }

    public void Initialize(GraphicsDevice device)
    {
        graphics = device ?? throw new ArgumentNullException(nameof(device));
        pixel?.Dispose();
        pixel = new(device, 1, 1);
        pixel.SetData([Color.White]);
    }

    public void SetSoundCommand(
        Action<ushort>? command)
    {
        soundCommand = command;
    }

    /// <summary>
    /// Developer builds (KrynnGame's developerUnlocked) keep Q to leave
    /// exploration, and Area works where the area is locked (the source's
    /// ParamStr(2) = cmpStr, explore.pas:340).
    /// </summary>
    public bool DeveloperShortcuts { get; set; }

    public void SetTextCharactersPerSecond(
        double charactersPerSecond) =>
        textReveal.SetCharactersPerSecond(
            charactersPerSecond);

    public void Reset()
    {
        session = null;
        ExitRequested = false;
        CampRequested = false;
        CampScreenRequest = null;
        MainMenuRequested = false;
        creatureCatalog = null;
        itemCatalog = null;
        scenePicture?.Dispose();
        scenePicture = null;
        scenePictureSource = null;
        DisposePortraitTextures();
        monsterSpriteTexture?.Dispose();
        monsterSpriteTexture = null;
        monsterSpriteSource = null;
        cursorTexture?.Dispose();
        cursorTexture = null;
        cursorSource = null;
        cursorTexture?.Dispose();
        cursorTexture = null;
        cursorSource = null;
        automatic = false;
        automaticPause.Cancel();
        timeMessagePause.Cancel();
        input.Reset([]);
    }

    public void SuppressHeldInput(KeyboardState keyboard)
    {
        input.Reset(keyboard.GetPressedKeys());
    }

    public void Start(
        CampSession camp,
        MonoGameExplorationStart? start = null,
        bool automatic = false)
    {
        ArgumentNullException.ThrowIfNull(camp);
        var world =
            camp.GetOrCreateKrynnWorld();
        // The map and script below come from the saved disk.
        start?.Disk?.Restore(world.CurrentDisk);
        var restoredMap =
            world.IsRestored &&
            world.View3D &&
            start?.MapLoader is { } mapLoader
                ? mapLoader(world.GeoMapId)
                : start?.Map;
        var restoredScript =
            world.IsRestored &&
            world.PreviousEclId > 0 &&
            start?.ScriptLoader is { } scriptLoader
                ? scriptLoader(world.PreviousEclId)
                : world.PreviousEclId > 0 &&
                  start?.ScriptLoader is { } currentScriptLoader
                    ? currentScriptLoader(world.PreviousEclId)
                    : start?.SceneScript;
        var restoredFacing =
            world.IsRestored
                ? (MapFacing)world.Facing
                : start?.Facing ?? MapFacing.North;
        if (restoredFacing is not
            (MapFacing.North or
             MapFacing.East or
             MapFacing.South or
             MapFacing.West))
        {
            throw new InvalidDataException(
                $"Saved map facing {world.Facing} is invalid.");
        }
        // One random stream for the exploration session and the dice the
        // camp clock's effect expiry rolls (EffectRandom), as the source
        // has one RandSeed.
        var random = new SystemRandom();
        camp.EffectRandom = random;
        DisposeSkyTextures();
        skyLoader = start?.SkyLoader;
        session = new(
            camp.Party,
            camp.Clock,
            restoredMap ??
                CreateSyntheticMap(),
            world.IsRestored
                ? world.MapX
                : start?.X ?? 8,
            world.IsRestored
                ? world.MapY
                : start?.Y ?? 8,
            restoredFacing,
            random,
            restoredScript,
            start?.MapLoader,
            start?.PictureLoader,
            start?.ScriptLoader,
            start?.WallSetLoader,
            start?.SymbolLoader,
            start?.CreatureCatalog,
            soundCommand,
            world,
            start?.ItemCatalog,
            start?.FixedTreasureLoader,
            gameTime: camp,
            spriteLoader: start?.SpriteLoader,
            headLoader: start?.HeadLoader,
            bodyLoader: start?.BodyLoader,
            gameDisk: start?.Disk)
        {
            // explore.pas:340: ParamStr(2) = cmpStr lets Area work where
            // zone0^.areaLock is set.
            DeveloperUnlocked = DeveloperShortcuts,
            // eclvm.pas:EnterCamp, line 1783.
            ClearRecentlySaved = () => camp.RecentlySaved = false,
        };
        this.automatic = automatic;
        automaticPause.Cancel();
        closeUpPause.Cancel();
        timeMessagePause.Cancel();
        creatureCatalog = start?.CreatureCatalog;
        itemCatalog = start?.ItemCatalog;
        if (itemCatalog is not null)
        {
            // effhndlr.pas:982: effect expiry on the camp clock needs
            // RecalcStats.
            var recalculation =
                new EquipmentRecalculationService(itemCatalog);
            camp.StatsRecalculation =
                character => recalculation.Recalculate(character);
        }
        dungeonCombatTiles = start?.DungeonCombatTiles;
        wildernessCombatTiles = start?.WildernessCombatTiles;
        randomCombatTiles = start?.RandomCombatTiles;
        combatSprites = start?.CombatSprites;
        commonWallSymbols =
            start?.SymbolLoader?.Invoke(203);
        automapAtlas?.Dispose();
        automapAtlas = null;
        automapSymbols = LoadAutomapSymbols(start?.SymbolLoader);
        cursorSource = start?.CursorPicture;
        cursorTexture = cursorSource is null
            ? null
            : MonoGamePresentationHelpers.RenderPicture(
                graphics ??
                throw new InvalidOperationException(
                    "Exploration has not been initialized."),
                cursorSource);
        // eclvm.pas:GameLoop, line 2101: the map menu starts on the
        // command menu.
        session.MapMenu.ResetMovementMode();
        session.InitializeScene();
        session.MenuFont = MenuText;
        input.Reset([]);
        ignoreClick = true;
        ExitRequested = false;
        CampRequested = false;
        CampScreenRequest = null;
    }

    public void Update(
        GameTime gameTime,
        KeyboardState keyboard,
        MouseState mouse = default,
        (int X, int Y, int Width, int Height) frame = default)
    {
        if (session is null)
        {
            return;
        }
        var click = pointer.Click(mouse, frame);
        if (ignoreClick)
        {
            click = null;
            ignoreClick = mouse.LeftButton == ButtonState.Pressed;
        }
        if (session.CloseUpHeld)
        {
            // Before the text starts typing; keys are not read.
            input.Update(keyboard.GetPressedKeys());
            if (!closeUpPause.IsWaiting)
            {
                closeUpPause.Start(CloseUpHoldSeconds);
            }
            if (closeUpPause.Advance(
                    gameTime.ElapsedGameTime.TotalSeconds))
            {
                closeUpPause.Cancel();
                session.RevealCloseUp();
            }
            return;
        }
        SyncText(session);
        textReveal.Advance(
            gameTime.ElapsedGameTime.TotalSeconds);
        if (textReveal.Complete &&
            session.LeftoverBottomMenu is not null)
        {
            // The script has ended (explore.pas:MapMainMenu redraws the
            // bottom row) once its reply is typed.
            session.ClearLeftoverBottomMenu();
        }
        input.Update(keyboard.GetPressedKeys());
        if (session.HasTimeMessage)
        {
            // textrend.pas:514-517 PauseOnly after each effect handler
            // message, bottom line or CreatureDowned sound: a timed wait,
            // no key. The sound plays as its pause starts
            // (cbtmap.pas:530-531).
            if (!timeMessagePause.IsWaiting)
            {
                if (session.TimeMessageSound is { } sound)
                {
                    soundCommand?.Invoke(sound);
                }
                timeMessagePause.Start(session.TimeMessagePauseSeconds);
            }
            if (timeMessagePause.Advance(
                    gameTime.ElapsedGameTime.TotalSeconds))
            {
                timeMessagePause.Cancel();
                session.AdvanceTimeMessage();
            }
            return;
        }
        if (session.AwaitingEclInput)
        {
            if (session.InteractionKind !=
                    EclEventKind.Combat &&
                !textReveal.Complete)
            {
                return;
            }
            if (session.EncounterWindowPending)
            {
                // eclvm.pas:EclEncounter, lines 1331 and 1309: "Both sides
                // wait." is typed, then the next pass clears the window
                // for its own message with no key between.
                session.ShowEncounterWindow();
                return;
            }
            if (automatic &&
                session.InteractionKind is
                    EclEventKind.Print or
                    EclEventKind.Delay or
                    EclEventKind.AdvancePictureFrame or
                    EclEventKind.Damage)
            {
                if (session.InteractionKind ==
                        EclEventKind.Print &&
                    !textReveal.Complete)
                {
                    return;
                }
                if (!automaticPause.IsWaiting)
                {
                    automaticPause.Start(0.9);
                }
                if (automaticPause.Advance(
                        gameTime.ElapsedGameTime.TotalSeconds))
                {
                    automaticPause.Cancel();
                    session.SubmitAutomaticInteraction();
                }
                return;
            }
            if (session.InteractionKind is
                    EclEventKind.Delay or
                    EclEventKind.AdvancePictureFrame)
            {
                // textrend.pas:514-517 PauseOnly: a timed wait of
                // gameDelay x 100 ms, no key read.
                if (!automaticPause.IsWaiting)
                {
                    automaticPause.Start(session.TimeMessagePauseSeconds);
                }
                if (automaticPause.Advance(
                        gameTime.ElapsedGameTime.TotalSeconds))
                {
                    automaticPause.Cancel();
                    session.SubmitAutomaticInteraction();
                    ConsumeServiceEntries();
                }
                return;
            }
            if (session.InteractionKind ==
                EclEventKind.Print)
            {
                if (keyboard.GetPressedKeys().Any(
                        key => input.IsPressed(key)))
                {
                    session.SubmitInteraction();
                }
                return;
            }
            if (session.InteractionKind ==
                EclEventKind.Combat)
            {
                return;
            }
            if (session.HorizontalMenu is not null ||
                session.CharacterPickQuery is not null)
            {
                var kind = session.InteractionKind;
                // eclmenu.pas:MenuHorizontalCharacterSelect and charhlp.pas:SelectChar: the shared script menu takes the keys and
                // clicks.
                foreach (var key in PressedMenuKeys())
                {
                    session.PressInteractionKey(key);
                    if (!session.AwaitingEclInput || session.InteractionKind != kind)
                    {
                        click = null;
                        break;
                    }
                }
                if (click is { } menuCell)
                {
                    session.ClickInteraction(menuCell.Column, menuCell.Row);
                }
                ConsumeServiceEntries();
                return;
            }
            else if (session.InteractionKind == EclEventKind.VerticalMenu)
            {
                foreach (var key in PressedMenuKeys())
                {
                    session.PressInteractionKey(key);
                    if (!session.AwaitingEclInput || session.InteractionKind != EclEventKind.VerticalMenu)
                    {
                        click = null;
                        break;
                    }
                }
                if (click is { } listCell)
                {
                    session.ClickInteraction(listCell.Column, listCell.Row);
                }
                ConsumeServiceEntries();
                return;
            }
            else if (session.InteractionKind is EclEventKind.InputNumber or EclEventKind.InputString)
            {
                // Typed characters arrive through OnTextInput.
                if (Pressed(keyboard, Keys.Back))
                {
                    session.PressInteractionKey(MenuKey.Character('\b'));
                }
                if (Pressed(keyboard, Keys.Escape))
                {
                    session.PressInteractionKey(MenuKey.Escape);
                    ConsumeServiceEntries();
                    return;
                }
            }
            if (Pressed(keyboard, Keys.Enter))
            {
                session.SubmitInteraction();
                ConsumeServiceEntries();
            }
            return;
        }

        if (DeveloperShortcuts &&
            Pressed(keyboard, Keys.Q))
        {
            // PORT DEFECT: a developer shortcut. explore.pas:MapMainMenu
            // has no quit; the player quits through camp.
            ExitRequested = true;
            return;
        }
        if (session.GameLoopStepPending)
        {
            // eclvm.pas:GameLoop, lines 2128-2142: the step's vmRun paused
            // and has ended; ResolveMovement and searchLocation follow
            // before the map menu is shown again.
            session.ContinueGameLoopStep();
            ConsumeServiceEntries();
            return;
        }
        if (session.LockedDoorMenu.IsActive)
        {
            // explore.pas:ResolveMovement, lines 480-521: the step into a
            // locked or held barrier waits on the Locked. menu before
            // GameLoop shows the map menu again.
            foreach (var key in PressedMenuKeys())
            {
                if (session.HandleLockedDoorKey(key).Ended)
                {
                    click = null;
                    break;
                }
            }
            if (click is { } doorCell && session.LockedDoorMenu.IsActive)
            {
                session.HandleLockedDoorClick(doorCell.Column, doorCell.Row);
            }
            ConsumeServiceEntries();
            return;
        }

        // eclvm.pas:GameLoop, line 2103: the map menu is shown again each
        // time the scripts hand control back, clearing moveLocked
        // (explore.pas, line 324).
        var menu = session.MapMenu;
        if (!menu.IsActive &&
            session.BeginMapMenu() is { } immediate)
        {
            // explore.pas, line 420: with zone0^.wildOn 0 no overland
            // menu is shown and GameLoop goes straight on to the step.
            Perform(immediate);
            ConsumeServiceEntries();
            return;
        }
        foreach (var key in PressedMenuKeys())
        {
            var result = menu.HandleKey(key);
            Perform(result);
            if (result.Ended || !menu.IsActive)
            {
                click = null;
                break;
            }
        }
        if (click is { } cell && menu.IsActive && !automatic)
        {
            menu.WildCell = (session.OverlandX, session.OverlandY);
            Perform(menu.HandleClick(cell.Column, cell.Row));
        }
        ConsumeServiceEntries();
    }

    /// <summary>
    /// The host's side of each explore.pas:MapMainMenu command
    /// (lines 335-458) and of eclvm.pas:GameLoop after the menu ends.
    /// </summary>
    private void Perform(MapMainMenuResult result)
    {
        var session = this.session!;
        switch (result.Command)
        {
            case MapMainMenuCommand.None:
            case MapMainMenuCommand.EnterMovement:
            case MapMainMenuCommand.ExitMovement:
                // Move's ClearBottomLine (explore.pas, lines 336 and 429)
                // is drawn with the next menu (BottomLine.Clear in
                // DrawScreen and DrawOverlandScreen).
                return;
            case MapMainMenuCommand.ToggleArea:
                session.Execute(ExplorationAction.ToggleAutomap);
                return;
            case MapMainMenuCommand.ToggleSearch:
                session.Execute(ExplorationAction.ToggleSearch);
                return;
            case MapMainMenuCommand.Cast:
                // explore.pas, lines 346-349: the menu has checked that
                // curChar is OKAY and set horizontalChoice to 1; the host
                // runs Camp.NoncombatCastMenu and the menu stays up.
                CampScreenRequest = CampMapCommand.Cast;
                return;
            case MapMainMenuCommand.View:
                // explore.pas, lines 350-353: the menu has set
                // horizontalChoice to 1; the host runs
                // ViewChar.ViewCharMenu and the menu stays up.
                CampScreenRequest = CampMapCommand.View;
                return;
            case MapMainMenuCommand.Look:
                // explore.pas, lines 362-368, then eclvm.pas:GameLoop,
                // lines 2107-2121; the map menu is shown again.
                session.Look();
                return;
            case MapMainMenuCommand.SelectCharacter:
                // explore.pas, lines 370-374: SelectPrevNextChar,
                // DisplayParty and PrintPositionAndTime; the menu stays up.
                if (result.Character is { } step)
                {
                    session.SelectCharacter(step);
                }
                return;
            case MapMainMenuCommand.Encamp:
                if (session.BeginCamp())
                {
                    CampRequested = true;
                }
                return;
            case MapMainMenuCommand.MoveForward:
                session.Execute(ExplorationAction.MoveForward);
                return;
            case MapMainMenuCommand.TurnAround:
                session.Execute(ExplorationAction.TurnAround);
                return;
            case MapMainMenuCommand.TurnLeft:
                session.Execute(ExplorationAction.TurnLeft);
                return;
            case MapMainMenuCommand.TurnRight:
                session.Execute(ExplorationAction.TurnRight);
                return;
            case MapMainMenuCommand.OverlandStep:
                // explore.pas, lines 446-458: a key that is not a
                // direction keeps the facing, and GameLoop's
                // ResolveMovement still steps that way.
                session.ExecuteOverland(
                    ToOverlandInput(
                        result.Facing ?? session.OverlandFacing));
                return;
            default:
                throw new InvalidOperationException(
                    $"Unsupported map menu command {result.Command}.");
        }
    }

    private static ExplorationInput ToOverlandInput(
        OverlandFacing facing) =>
        facing switch
        {
            OverlandFacing.North => ExplorationInput.Up,
            OverlandFacing.NorthEast => ExplorationInput.PageUp,
            OverlandFacing.East => ExplorationInput.Right,
            OverlandFacing.SouthEast => ExplorationInput.PageDown,
            OverlandFacing.South => ExplorationInput.Down,
            OverlandFacing.SouthWest => ExplorationInput.End,
            OverlandFacing.West => ExplorationInput.Left,
            _ => ExplorationInput.Home,
        };

    /// <summary>
    /// The keys MenuHorizontal reads (gameio.pas:ReadGameKey), newly
    /// pressed this frame: letters, digits (the number pad as digits),
    /// Space, Enter, Escape and '\' as characters, and the arrow, Home,
    /// End, Page, Insert, Delete and F1-F10 keys as extended scan codes.
    /// </summary>
    private IEnumerable<MenuKey> PressedMenuKeys()
    {
        foreach (var (key, menuKey) in MenuKeyMap)
        {
            if (input.IsPressed(key))
            {
                yield return menuKey;
            }
        }
    }

    private static readonly (Keys Key, MenuKey MenuKey)[] MenuKeyMap =
        BuildMenuKeyMap();

    private static (Keys, MenuKey)[] BuildMenuKeyMap()
    {
        var map = new List<(Keys, MenuKey)>
        {
            (Keys.Enter, MenuKey.Enter),
            (Keys.Escape, MenuKey.Escape),
            (Keys.Space, MenuKey.Space),
            (Keys.OemPipe, MenuKey.Character('\\')),
            (Keys.OemBackslash, MenuKey.Character('\\')),
            (Keys.Up, MenuKey.Up),
            (Keys.Down, MenuKey.Down),
            (Keys.Left, MenuKey.Left),
            (Keys.Right, MenuKey.Right),
            (Keys.Home, MenuKey.Scan(MenuScanCode.Home)),
            (Keys.End, MenuKey.Scan(MenuScanCode.End)),
            (Keys.PageUp, MenuKey.Scan(MenuScanCode.PageUp)),
            (Keys.PageDown, MenuKey.Scan(MenuScanCode.PageDown)),
            (Keys.Insert, MenuKey.Scan(82)),
            (Keys.Delete, MenuKey.Scan(83)),
        };
        for (var key = Keys.A; key <= Keys.Z; key++)
        {
            map.Add((key, MenuKey.Character((char)('a' + (key - Keys.A)))));
        }
        for (var digit = 0; digit <= 9; digit++)
        {
            var character = MenuKey.Character((char)('0' + digit));
            map.Add((Keys.D0 + digit, character));
            map.Add((Keys.NumPad0 + digit, character));
        }
        for (var function = 0; function < 10; function++)
        {
            // F1-F10 are scan codes 59-68.
            map.Add((Keys.F1 + function, MenuKey.Scan((byte)(59 + function))));
        }
        return map.ToArray();
    }

    public void AcknowledgeCampScreenRequest() =>
        CampScreenRequest = null;

    /// <summary>
    /// The map's Cast or View has returned; see
    /// ExplorationSession.ReturnToMapMenu. The map menu is still up.
    /// </summary>
    public void ReturnToMapMenu(
        bool redraw,
        KeyboardState keyboard)
    {
        session?.ReturnToMapMenu(redraw);
        SuppressHeldInput(keyboard);
        ignoreClick = true;
    }

    /// <summary>
    /// The map under the map's cast flow: the view frame and the 3D view
    /// (or the automap) that DisplayNoncombatInterface draws for VIEW_3D
    /// (charhlp.pas:1544-1551). The camp host draws the roster and the
    /// position line over it.
    /// </summary>
    public void DrawCastBackdrop(
        SpriteBatch spriteBatch,
        MonoGameTextScreen screen)
    {
        if (session is null)
        {
            return;
        }
        DrawViewFrame(spriteBatch, screen);
        if (session.NoncombatLayout.Backdrop == NoncombatBackdrop.MapView)
        {
            DrawMapView(spriteBatch, screen, session);
        }
    }

    /// <summary>
    /// mapview.pas:DisplayMapView in the 3D interface: view3d.pas:
    /// Display3DMapView draws the automap when it is on (line 296,
    /// DrawAutoMap) and otherwise the backdrop, the walls and the monster
    /// sprite, all in the view inset from cell 3,3.
    /// </summary>
    private void DrawMapView(
        SpriteBatch spriteBatch,
        MonoGameTextScreen screen,
        ExplorationSession session)
    {
        if (session.AutomapVisible)
        {
            DrawAutomap(spriteBatch, screen, session);
            return;
        }
        DrawBackdrop(spriteBatch, session);
        DrawViewport(spriteBatch, screen, session);
        DrawMonsterSprite(spriteBatch, session);
    }

    /// <summary>
    /// The position line the map last printed (charhlp.pas:1562-1598).
    /// </summary>
    public string? PositionAndTime => session?.PositionAndTime;

    public void AcknowledgeCamp()
    {
        CampRequested = false;
        session?.ConsumeCampEntry();
    }

    public void AcknowledgeMainMenu()
    {
        MainMenuRequested = false;
        session?.ConsumeMainMenuEntry();
    }

    /// <summary>See ExplorationSession.ReturnFromCamp.</summary>
    /// <summary>
    /// Whether the view shows an ECL PICTURE or the overland map, both
    /// loaded from the PIC archive (eclvm.pas:361, charhlp.pas:1556).
    /// </summary>
    public bool ScenePictureShown => session?.ScenePictureId is not null;

    public void ReturnFromCamp(int? campHighlight)
    {
        ignoreClick = true;
        session?.ReturnFromCamp(campHighlight);
    }

    public void RunCampInterrupted()
    {
        session?.RunCampInterrupted();
    }

    /// <summary>See ExplorationSession.EndCamp.</summary>
    public void EndCamp()
    {
        session?.EndCamp();
    }

    /// <summary>
    /// Types what the script printed before its COMBAT: eclvm.pas:EclPrint
    /// (lines 408-428) has finished typing before EclCombat (lines 903-1007)
    /// runs. True while there is text left or it waits for a key, and the
    /// battle, shop, temple or treasure screen must wait.
    /// </summary>
    public bool TypeTextBeforeCombat(GameTime gameTime, KeyboardState keyboard)
    {
        if (session?.InteractionKind != EclEventKind.Combat)
        {
            return false;
        }
        SyncText(session);
        input.Update(keyboard.GetPressedKeys());
        if (!textReveal.Complete)
        {
            textReveal.Advance(gameTime.ElapsedGameTime.TotalSeconds);
            return true;
        }
        // The demo reads no keys.
        if (automatic || !session.TextAwaitsKey)
        {
            return false;
        }
        if (keyboard.GetPressedKeys().Any(key => input.IsPressed(key)))
        {
            session.AcknowledgeText();
        }
        return true;
    }

    private void SyncText(ExplorationSession current)
    {
        textReveal.SetText(current.SceneText);
        textReveal.SetCharactersPerSecond(
            1000.0 / (Math.Max(1, (int)current.CombatGameDelay) * 3));
    }

    public bool ResolveCombat(
        CombatOutcome outcome,
        ushort sourceCombatResult,
        ushort monstersDefeated,
        bool bankFlagRaised,
        bool demo = false)
    {
        var resumed = session?.SubmitCombat(
            outcome, sourceCombatResult, monstersDefeated, bankFlagRaised, demo) == true;
        // The screen is drawn before the next Update, so the text from
        // before the battle would show for that frame.
        if (session is not null)
        {
            SyncText(session);
        }
        if (resumed && session!.ConsumeCampEntry())
        {
            CampRequested = true;
        }
        if (resumed && session!.ConsumeMainMenuEntry())
        {
            MainMenuRequested = true;
        }
        return resumed;
    }

    public (IReadOnlyList<Item> Stock, ushort PriceLevel) BeginShop() =>
        session?.BeginShop() ??
        throw new InvalidOperationException("Exploration has not started.");

    public void BeginTemple()
    {
        if (session is null)
        {
            throw new InvalidOperationException(
                "Exploration has not started.");
        }
        session.BeginTemple();
    }

    public bool CompleteTemple(Money pool) =>
        CompleteService(session?.CompleteTemple(pool) == true);

    public bool CompleteShop(Money pool) =>
        CompleteService(session?.CompleteShop(pool) == true);

    private bool CompleteService(bool resumed)
    {
        if (session is not null)
        {
            SyncText(session);
        }
        if (resumed && session!.ConsumeCampEntry())
        {
            CampRequested = true;
        }
        if (resumed && session!.ConsumeMainMenuEntry())
        {
            MainMenuRequested = true;
        }
        return resumed;
    }

    /// <summary>
    /// The shop's view frame with the scene picture
    /// (charhlp.pas:DisplayNoncombatInterface, SHOP_TEMPLE).
    /// </summary>
    public void DrawShopBackdrop(
        SpriteBatch spriteBatch,
        MonoGameTextScreen screen)
    {
        if (session is null)
        {
            return;
        }
        DrawViewFrame(spriteBatch, screen);
        DrawScenePicture(spriteBatch, session);
    }

    public void OnTextInput(
        object? sender,
        TextInputEventArgs args)
    {
        session?.TypeInteraction(args.Character);
    }

    public void Draw(
        SpriteBatch spriteBatch,
        MonoGameTextScreen screen)
    {
        menuRegions.Clear();
        if (session is null)
        {
            return;
        }

        DrawScreen(spriteBatch, screen, session);
        if (session.LeftoverBottomMenu is { } leftover)
        {
            // eclvm.pas:EclParlay leaves its menu on row 24 while the
            // script types its reply.
            screen.Write(0, 24, 0, 0, new string(' ', 40));
            DrawScriptMenu(screen, leftover.Menu, leftover.Selection);
        }
        if (session.TimeMessageWindow is { } window)
        {
            DrawTimeMessage(screen, window);
        }
        if (session.TimeBottomLine is { } bottomLine)
        {
            // charhlp.pas:965-971 PrintBottomLine: row 24 cleared, the text
            // in light green from column 0.
            screen.Write(0, 24, 0, 0, new string(' ', 40));
            screen.Write(0, 24, 10, 0, Truncate(bottomLine, 40));
            menuRegions.Remove(BottomMenuRow);
        }
        if (session.TimePrompt is { } prompt)
        {
            // textrend.pas:506-512 PrintAndPause: row 24 cleared, the text
            // in its colours from column 0.
            screen.Write(0, 24, 0, 0, new string(' ', 40));
            screen.Write(
                0,
                24,
                prompt.Foreground,
                prompt.Background,
                Truncate(prompt.Text, 40));
            menuRegions.Remove(BottomMenuRow);
        }
    }

    /// <summary>
    /// charhlp.pas:973-994 PrintCreatureMessage outside combat: the message
    /// window (columns 1-38, rows 17-22) is cleared, the name goes on row 18
    /// and the text, in light green, wraps from row 19.
    /// </summary>
    private void DrawTimeMessage(
        MonoGameTextScreen screen,
        TempleMessageWindow window)
    {
        const byte messageColor = 10;
        var width = TempleMessageWindow.Right - TempleMessageWindow.Left + 1;
        for (var row = 17; row <= TempleMessageWindow.Bottom; row++)
        {
            screen.Write(
                TempleMessageWindow.Left,
                row,
                0,
                0,
                new string(' ', width));
        }
        if (window.CreatureName is { } name)
        {
            screen.Write(
                TempleMessageWindow.Left,
                18,
                CreatureNameColor.For(
                    window.CreatureInPlay,
                    false,
                    window.CreatureReadyToTrain),
                0,
                Truncate(name, width));
        }
        var textRow = window.FirstTextRow;
        foreach (var line in textLayout.Wrap(window.Text, width))
        {
            if (textRow > TempleMessageWindow.Bottom)
            {
                break;
            }
            screen.Write(
                TempleMessageWindow.Left,
                textRow++,
                messageColor,
                0,
                line);
        }
    }

    private void DrawScreen(
        SpriteBatch spriteBatch,
        MonoGameTextScreen screen,
        ExplorationSession session)
    {
        screen.Clear();
        if (session.AwaitingEclInput &&
            !session.CloseUpHeld &&
            !session.IsOverland &&
            session.InteractionKind is not
                (EclEventKind.Print or
                 EclEventKind.Combat or
                 EclEventKind.Delay or
                 EclEventKind.AdvancePictureFrame))
        {
            if (session.InteractionKind == EclEventKind.EncounterMenu &&
                session.ScenePicture is null &&
                !session.PortraitShown)
            {
                DrawEncounterInteraction(spriteBatch, screen, session);
                return;
            }
            DrawEclInteraction(spriteBatch, screen, session);
            return;
        }
        if (session.IsOverland)
        {
            DrawOverlandScreen(spriteBatch, screen, session);
            return;
        }
        // charhlp.pas:DisplayNoncombatInterface, VIEW_3D (lines 1544-1551):
        // the view frame (drawn last, below), the 3D view or automap in
        // the inset unless zone0^.areaView, DisplayParty and the position
        // line.
        var layout = session.NoncombatLayout;
        if (layout.Backdrop == NoncombatBackdrop.MapView)
        {
            DrawMapView(spriteBatch, screen, session);
        }
        if (!session.CloseUpHeld)
        {
            DrawScenePicture(spriteBatch, session);
        }
        // A close-up hold hides only the picture: eclmenu.pas:DisplayMonster,
        // lines 379-423, leaves the message window alone. Text the script has
        // cleared since it was typed stays hidden.
        if (textReveal.VisibleText.Length > 0 &&
            (!session.CloseUpHeld ||
             session.SceneText.StartsWith(textReveal.VisibleText, StringComparison.Ordinal)))
        {
            var row = 17;
            foreach (var line in MessageLines(textReveal.VisibleText)
                         .Take(6))
            {
                // eclvm.pas:EclPrint, lines 420 and 424: the message
                // window (1,17)-(38,22) in LightGreen on Black, as the
                // other ECL text screens draw it.
                screen.Write(
                    1,
                    row++,
                    10,
                    0,
                    line);
            }
        }
        DrawNoncombatPanel(screen, session);
        if (session.InteractionKind is
            EclEventKind.Print or EclEventKind.Combat or
            EclEventKind.Delay or EclEventKind.AdvancePictureFrame)
        {
            // No map menu while the script runs or before the battle:
            // eclvm.pas:EclHorizontalMenu, line 690, and combatst.pas:829
            // leave row 24 clear.
            BottomLine.Clear(screen);
            if (textReveal.Complete &&
                !automatic &&
                (session.TextAwaitsKey ||
                 session.InteractionKind == EclEventKind.Print))
            {
                DrawContinuePrompt(screen);
            }
        }
        else if (session.LockedDoorMenu.IsActive)
        {
            DrawLockedDoorMenu(screen, session);
        }
        else
        {
            // explore.pas:MapMainMenu, lines 331 and 377: MenuHorizontal
            // on row 24 with LightGreen text and White hotkeys and
            // highlight. Move's ClearBottomLine (line 336) comes before
            // the Exit menu; the row is cleared before every frame's menu,
            // which MenuHorizontal's own clear past the menu text
            // (menucore.pas, lines 197-199) leaves looking the same.
            BottomLine.Clear(screen);
            if (!automatic)
            {
                // eclvm.pas:GameLoop, lines 2082-2090: the demo removes
                // the party after the entry script and never reaches
                // MapMainMenu, so no menu is drawn while it runs.
                DrawMapMenu(screen, session);
            }
        }
        DrawFrameForPicture(spriteBatch, screen, session);
    }

    // DECIDED: user override. textrend.pas:DisplayMessageWindow, line
    // 400, shows 'Press any key to continue' in LightMagenta; the port shows
    // the highlighted Enter prompt, black on White. Any key still continues.
    private static void DrawContinuePrompt(MonoGameTextScreen screen) =>
        screen.Write(0, 24, 0, 15, "press <enter>/<return> to continue");

    /// <summary>
    /// The party roster and position line, which stay on screen while a
    /// script's picture or encounter is up.
    /// </summary>
    private void DrawNoncombatPanel(
        MonoGameTextScreen screen,
        ExplorationSession session)
    {
        var layout = session.NoncombatLayout;
        if (layout.Party &&
            session.PartyPanelColumn is { } partyColumn)
        {
            // charhlp.pas:DisplayParty (lines 519-571), with curChar
            // highlighted.
            MonoGamePresentationHelpers.DrawPartyRoster(
                screen,
                session.Party,
                session.Party.Current,
                itemCatalog,
                partyColumn);
        }
        if (layout.PositionAndTime &&
            session.PositionAndTime is { } positionAndTime)
        {
            // charhlp.pas:PrintPositionAndTime, lines 1596-1597: the line
            // as last printed.
            screen.Write(
                PositionAndTimeLine.Column,
                PositionAndTimeLine.Row,
                10,
                0,
                positionAndTime);
        }
    }

    /// <summary>
    /// portrait.pas:DisplayBigPic (lines 255-261): a big picture draws the
    /// row divider, not the view frame whose column divider and party
    /// panel would cross it.
    /// </summary>
    private void DrawFrameForPicture(
        SpriteBatch spriteBatch,
        MonoGameTextScreen screen,
        ExplorationSession session)
    {
        if (session.BigPictureShown)
        {
            DrawRowDivider(spriteBatch, screen);
            return;
        }
        DrawViewFrame(spriteBatch, screen);
    }

    private void DrawOverlandScreen(
        SpriteBatch spriteBatch,
        MonoGameTextScreen screen,
        ExplorationSession session)
    {
        if (session.AwaitingEclInput &&
            session.ViewFrameVisible)
        {
            // eclvm.pas:EclClearBox, lines 1617-1630, then EclPicture,
            // lines 360-362: a town scene on the overland (the outpost)
            // keeps CLEAR BOX's view frame and shows a small picture in
            // its inset at 3,3.
            DrawViewFrame(spriteBatch, screen);
            DrawScenePicture(spriteBatch, session);
            // charhlp.pas:DisplayParty, lines 529-571: CLEAR BOX runs
            // while the script has VIEW_3D set, so the roster is drawn at
            // column 17 with the current character highlighted, and it
            // stays on screen after the script returns to the overland.
            MonoGamePresentationHelpers.DrawPartyRoster(
                screen,
                session.Party,
                session.Party.Current,
                itemCatalog,
                panelColumn: 17);
            if (session.PositionAndTime is { } positionAndTime)
            {
                screen.Write(
                    PositionAndTimeLine.Column,
                    PositionAndTimeLine.Row,
                    10,
                    0,
                    positionAndTime);
            }
            DrawOverlandInteraction(screen, session);
            return;
        }
        DrawRowDivider(
            spriteBatch,
            screen);
        DrawScenePicture(
            spriteBatch,
            session,
            x: MonoGameTextScreen.CharacterWidth,
            y: MonoGameTextScreen.CharacterHeight);
        if (cursorTexture is not null &&
            session.OverlandCursorVisible)
        {
            spriteBatch.Draw(
                cursorTexture,
                new Rectangle(
                    (session.OverlandX + 1) *
                    MonoGameTextScreen.CharacterWidth,
                    (session.OverlandY + 1) *
                    MonoGameTextScreen.CharacterHeight,
                    cursorTexture.Width,
                    cursorTexture.Height),
                Color.White);
        }
        if (session.AwaitingEclInput)
        {
            DrawOverlandInteraction(screen, session);
            return;
        }
        // explore.pas:MapMainMenu, lines 424 and 440: MenuHorizontal
        // with LightGreen menu text and White hotkeys/highlight, after
        // Move's ClearBottomLine (line 429), as in the 3D view.
        BottomLine.Clear(screen);
        if (!automatic)
        {
            // The demo never reaches MapMainMenu (eclvm.pas:2082-2090).
            DrawMapMenu(screen, session);
        }
    }

    // explore.pas:MapMainMenu's MenuHorizontal row. The shared menu draws it on MenuCanvas; without the game's font (no game data) the
    // words are written on the text grid.
    private void DrawMapMenu(MonoGameTextScreen screen, ExplorationSession session)
    {
        if (MenuCanvas is { } canvas && MenuText is { } text)
        {
            session.MapMenu.Draw(canvas, text);
            menuRegions.Add(BottomMenuRow);
            return;
        }
        screen.Write(0, 24, 10, 0, session.MapMenu.MenuText);
    }

    // explore.pas:ResolveMovement, lines 493-494 and 514-515: 'Locked. ' and the choices on row 24, as DrawMapMenu draws.
    private void DrawLockedDoorMenu(MonoGameTextScreen screen, ExplorationSession session)
    {
        if (MenuCanvas is { } canvas && MenuText is { } text)
        {
            session.LockedDoorMenu.Draw(canvas, text);
            menuRegions.Add(BottomMenuRow);
            return;
        }
        screen.Write(0, 24, 10, 0, LockedDoorMenuSession.QueryText + session.LockedDoorMenu.MenuText);
    }

    private void DrawOverlandInteraction(
        MonoGameTextScreen screen,
        ExplorationSession session)
    {
        var row = 17;
        foreach (var line in MessageLines(textReveal.VisibleText)
                     .Take(6))
        {
            screen.Write(1, row++, 10, 0, line);
        }

        if (!textReveal.Complete)
        {
            return;
        }

        if (DrawCharacterPick(screen, session))
        {
            return;
        }
        if (session.TextAwaitsKey && !automatic)
        {
            DrawContinuePrompt(screen);
            return;
        }
        if (session.InteractionKind == EclEventKind.Print)
        {
            screen.Write(0, 24, 8, 0, "Press any key");
            return;
        }
        if (session.InteractionKind is
            EclEventKind.InputNumber or EclEventKind.InputString)
        {
            // textrend.pas:ReadString, lines 421-434: the prompt row is
            // cleared and each typed character is drawn white on black
            // from column 1 (the ECL query is empty), with no cursor.
            if (session.InteractionInput.Length > 0)
            {
                screen.Write(
                    1,
                    24,
                    15,
                    0,
                    Truncate(session.InteractionInput, 39));
            }
            return;
        }
        if (session.InteractionOptions.Count == 0)
        {
            return;
        }

        if (session.HorizontalMenu is { } horizontal)
        {
            DrawScriptMenu(
                screen,
                horizontal,
                session.InteractionSelection);
            return;
        }

        for (var index = 0;
             index < session.InteractionOptions.Count;
             index++)
        {
            var selected =
                index == session.InteractionSelection;
            screen.Write(
                0,
                17 + index,
                selected ? (byte)0 : (byte)10,
                selected ? (byte)15 : (byte)0,
                Truncate(session.InteractionOptions[index], 38));
        }
    }

    public void Dispose()
    {
        scenePicture?.Dispose();
        scenePicture = null;
        scenePictureSource = null;
        DisposePortraitTextures();
        monsterSpriteTexture?.Dispose();
        monsterSpriteTexture = null;
        monsterSpriteSource = null;
        commonWallAtlas?.Dispose();
        commonWallAtlas = null;
        commonWallSymbols = null;
        automapAtlas?.Dispose();
        automapAtlas = null;
        automapSymbols = null;
        pixel?.Dispose();
        pixel = null;
        for (var slot = 0; slot < wallAtlases.Length; slot++)
        {
            wallAtlases[slot]?.Dispose();
            wallAtlases[slot] = null;
            wallSymbolSources[slot] = null;
        }
        DisposeSkyTextures();
        graphics = null;
        frameRenderer.Dispose();
    }

    private void DrawBackdrop(
        SpriteBatch spriteBatch,
        ExplorationSession session)
    {
        // view3d.pas:DrawBackdrop, lines 153-155: FillPicRect from byte
        // column 2, scanline 16 of the view buffer, which
        // blit.pas:FlushView (lines 818-822) puts one cell right and down:
        // cell 3,3.
        var layout = ExplorationBackdropLayout.Ega;
        var x = ViewInsetColumn * MonoGameTextScreen.CharacterWidth;
        var y = ViewInsetRow * MonoGameTextScreen.CharacterHeight;
        DrawBackdropBand(
            spriteBatch,
            x,
            y,
            layout.Width,
            layout.SkyHeight,
            session.SkyColor);
        // view3d.pas:153: viewHorizonLower, which stays 0 outside CGA.
        DrawBackdropBand(
            spriteBatch,
            x,
            y + layout.SkyHeight,
            layout.Width,
            layout.HorizonHeight,
            0);
        DrawBackdropBand(
            spriteBatch,
            x,
            y + layout.SkyHeight + layout.HorizonHeight,
            layout.Width,
            layout.FloorHeight,
            8);
        foreach (var placement in session.SkyPictures)
        {
            if (SkyTexture(placement.Picture) is { } texture)
            {
                spriteBatch.Draw(
                    texture,
                    new Vector2(
                        x + placement.Column * MonoGameTextScreen.CharacterWidth,
                        y + placement.Row * MonoGameTextScreen.CharacterHeight),
                    Color.White);
            }
        }
    }

    private Texture2D? SkyTexture(SkyPictureKind kind)
    {
        if (skyLoader is null)
        {
            return null;
        }
        if (!skyTextures.TryGetValue(kind, out var texture))
        {
            texture = MonoGamePresentationHelpers.RenderPicture(
                graphics ??
                    throw new InvalidOperationException(
                        "Exploration has not been initialized."),
                skyLoader((byte)kind),
                SkyTransparentColor);
            skyTextures.Add(kind, texture);
        }
        return texture;
    }

    private void DisposeSkyTextures()
    {
        foreach (var texture in skyTextures.Values)
        {
            texture.Dispose();
        }
        skyTextures.Clear();
    }

    private void DrawBackdropBand(
        SpriteBatch spriteBatch,
        int x,
        int y,
        int width,
        int height,
        byte color)
    {
        spriteBatch.Draw(
            pixel,
            new Rectangle(x, y, width, height),
            EgaPalette.Color(color));
    }

    // A PRINT RETURN leaves an empty row (eclvm.pas:EclPrintReturn, lines
    // 1602-1613), which wrapping alone would drop.
    private IEnumerable<string> MessageLines(string text) =>
        text.Split('\n')
            .SelectMany(paragraph =>
                string.IsNullOrWhiteSpace(paragraph)
                    ? [string.Empty]
                    : textLayout.Wrap(paragraph, 38));

    /// <summary>
    /// ENCOUNTER MENU in the 3D view (eclvm.pas:EclEncounter, lines
    /// 1273-1314): the view, the message window at rows 17-22 in light
    /// green and the menu on row 24.
    /// </summary>
    private void DrawEncounterInteraction(
        SpriteBatch spriteBatch,
        MonoGameTextScreen screen,
        ExplorationSession session)
    {
        if (session.NoncombatLayout.Backdrop == NoncombatBackdrop.MapView)
        {
            DrawMapView(spriteBatch, screen, session);
        }
        DrawNoncombatPanel(screen, session);
        DrawViewFrame(spriteBatch, screen);
        var row = 17;
        foreach (var line in MessageLines(textReveal.VisibleText)
                     .Take(6))
        {
            screen.Write(1, row++, 10, 0, line);
        }
        if (textReveal.Complete &&
            !session.EncounterWindowPending &&
            session.HorizontalMenu is { } horizontal)
        {
            DrawScriptMenu(
                screen,
                horizontal,
                session.InteractionSelection);
        }
    }

    /// <summary>
    /// portrait.pas:Show3DSprite (lines 229-242): the sprite frame for the
    /// monster's distance, masked, at its origin in the view
    /// (BlitTileClipped at originX + 2, originY + 2, as the wall slices are
    /// put at x + 2, y + 2, view3d.pas, line 207), which
    /// blit.pas:FlushView puts one cell right and down.
    /// </summary>
    private void DrawMonsterSprite(
        SpriteBatch spriteBatch,
        ExplorationSession session)
    {
        if (session.MonsterSpriteFrame is not { } frame)
        {
            return;
        }
        if (!ReferenceEquals(monsterSpriteSource, frame))
        {
            monsterSpriteTexture?.Dispose();
            var pixels = new Color[frame.Image.Pixels.Length];
            for (var index = 0; index < pixels.Length; index++)
            {
                pixels[index] = frame.Image.Transparent[index]
                    ? Color.Transparent
                    : EgaPalette.Color(frame.Image.Pixels[index]);
            }
            monsterSpriteTexture = new Texture2D(
                graphics ??
                    throw new InvalidOperationException(
                        "Exploration has not been initialized."),
                frame.PixelWidth,
                frame.Height);
            monsterSpriteTexture.SetData(pixels);
            monsterSpriteSource = frame;
        }
        spriteBatch.Draw(
            monsterSpriteTexture,
            new Rectangle(
                (ViewInsetColumn + frame.OriginX) *
                    MonoGameTextScreen.CharacterWidth,
                (ViewInsetRow + frame.OriginY) *
                    MonoGameTextScreen.CharacterHeight,
                frame.PixelWidth,
                frame.Height),
            Color.White);
    }

    /// <summary>
    /// A script waiting for input: the game screen stays up, with the 3D
    /// view or the script's picture, the party and the message window.
    /// </summary>
    private void DrawEclInteraction(
        SpriteBatch spriteBatch,
        MonoGameTextScreen screen,
        ExplorationSession session)
    {
        if (session.NoncombatLayout.Backdrop == NoncombatBackdrop.MapView)
        {
            DrawMapView(spriteBatch, screen, session);
        }
        DrawFrameForPicture(spriteBatch, screen, session);
        DrawScenePicture(spriteBatch, session);
        DrawNoncombatPanel(screen, session);
        if (session.InteractionKind == EclEventKind.VerticalMenu)
        {
            DrawEclVerticalMenu(screen, session);
            return;
        }
        var row = 17;
        // PORT DEFECT: eclmenu.pas:EclInflictDamage, lines 1138-1147, waits for Enter and starts a new page when the
        // window is full; only the first six lines are drawn here, so later damage lines are not seen.
        foreach (var line in MessageLines(textReveal.VisibleText)
                     .Take(6))
        {
            screen.Write(
                1,
                row++,
                10,
                0,
                line);
        }

        if (session.InteractionKind == EclEventKind.Damage)
        {
            // PORT DEFECT: eclvm.pas:EclDamage, lines 1578-1583, shows 'The
            // entire party is killed!' in a full-screen window for three
            // seconds; the port keeps the game screen.
            if (session.DamageKilledParty)
            {
                screen.Write(1, 22, 10, 0, "The entire party is killed!");
            }
            // eclvm.pas:EclDamage, line 1586.
            screen.Write(0, 24, 15, 0, "press <enter>/<return> to continue");
            return;
        }
        if (DrawCharacterPick(screen, session))
        {
            return;
        }
        if (session.HorizontalMenu is { } horizontal)
        {
            DrawScriptMenu(
                screen,
                horizontal,
                session.InteractionSelection);
            return;
        }
        if (session.InteractionKind == EclEventKind.VerticalMenu)
        {
            DrawEclVerticalMenu(screen, session);
            return;
        }
        // textrend.pas:ReadString, lines 421-434: white on black from column 1, with no cursor.
        screen.Write(1, 24, 15, 0, Truncate(session.InteractionInput, 39));
    }

    /// <summary>
    /// eclvm.pas:EclVMenu (lines 603-640): the message at the top of the
    /// message window, the choices below it and 'Select' on row 24.
    /// </summary>
    private void DrawEclVerticalMenu(
        MonoGameTextScreen screen,
        ExplorationSession session)
    {
        var row = 17;
        foreach (var line in textLayout.Wrap(session.InteractionTitle, 38)
                     .Take(5))
        {
            screen.Write(1, row++, 10, 0, line);
        }
        if (session.VerticalMenu is null || MenuCanvas is not { } canvas)
        {
            return;
        }
        // The shared list draws on the session's canvas; its rows and the bottom row are shown from MenuCanvas.
        var source = session.VerticalMenuCanvas;
        var top = session.VerticalMenuFirstRow * 8;
        foreach (var region in new[] { (X: 0, Y: top, Width: 320, Height: (23 * 8) - top, Transparent: false), BottomMenuRow })
        {
            Array.Copy(source.Pixels, region.Y * 320, canvas.Pixels, region.Y * 320, region.Height * 320);
            menuRegions.Add(region);
        }
    }

    /// <summary>
    /// view3d.pas:DrawAutoMap (lines 87-122): the 11x11 window of 8x8
    /// set-4 symbols (8x8 file 202, gameinit.pas:211) in the view inset,
    /// then the party's arrow.
    /// </summary>
    private void DrawAutomap(
        SpriteBatch spriteBatch,
        MonoGameTextScreen screen,
        ExplorationSession session)
    {
        var window = AutomapWindow.Build(
            session.Map,
            session.IsExplored,
            session.SecretDoorAt,
            session.IsAreaExit,
            session.IsStairs);
        var atlas = AutomapAtlas();
        for (var row = 0; row < AutomapWindow.Size; row++)
        {
            for (var column = 0; column < AutomapWindow.Size; column++)
            {
                DrawAutomapSymbol(
                    spriteBatch,
                    screen,
                    atlas,
                    column,
                    row,
                    window.SymbolAt(column, row));
            }
        }
        DrawAutomapSymbol(
            spriteBatch,
            screen,
            atlas,
            window.ArrowColumn,
            window.ArrowRow,
            window.ArrowSymbol);
        // After the arrow, so the party's own cell shows its doors.
        for (var row = 0; row < AutomapWindow.Size; row++)
        {
            for (var column = 0; column < AutomapWindow.Size; column++)
            {
                DrawAutomapDoors(
                    spriteBatch,
                    column,
                    row,
                    window.DoorsAt(column, row),
                    window.ExitsAt(column, row),
                    dotted: false,
                    window);
                DrawAutomapDoors(
                    spriteBatch,
                    column,
                    row,
                    window.SecretDoorsAt(column, row),
                    window.ExitsAt(column, row),
                    dotted: true,
                    window);
            }
        }
    }

    // A yellow bar over the middle half of each door's wall line; for a
    // secret door, dots over the whole line. Magenta leaves the area or is
    // stairs.
    private void DrawAutomapDoors(
        SpriteBatch spriteBatch,
        int column,
        int row,
        int doors,
        int exits,
        bool dotted,
        AutomapWindow window)
    {
        if (doors == 0 || pixel is null)
        {
            return;
        }
        var left = (AutomapWindow.ScreenColumn + column) * MonoGameTextScreen.CharacterWidth;
        var top = (AutomapWindow.ScreenRow + row) * MonoGameTextScreen.CharacterHeight;
        for (var side = 1; side <= 8; side <<= 1)
        {
            if ((doors & side) == 0)
            {
                continue;
            }
            var color = EgaPalette.Color((exits & side) != 0 ? AreaMapDoorBars.Magenta : AreaMapDoorBars.Yellow);
            foreach (var (x, y, width, height) in AreaMapDoorBars.Of(
                side, dotted, column, row, AutomapWindow.Size, IsDrawnAcross(window, column, row, side)))
            {
                spriteBatch.Draw(pixel, new Rectangle(left + x, top + y, width, height), color);
            }
        }
    }

    // Whether the cell across a side (the wall symbol's bit) is on the map.
    private static bool IsDrawnAcross(AutomapWindow window, int column, int row, int side)
    {
        var (x, y) = side switch
        {
            1 => (column, row - 1),
            2 => (column + 1, row),
            4 => (column, row + 1),
            _ => (column - 1, row),
        };
        return x is >= 0 and < AutomapWindow.Size && y is >= 0 and < AutomapWindow.Size &&
            window.SymbolAt(x, y) != AutomapWindow.UnexploredSymbol;
    }

    private void DrawAutomapSymbol(
        SpriteBatch spriteBatch,
        MonoGameTextScreen screen,
        Texture2D? atlas,
        int column,
        int row,
        int symbol)
    {
        if (symbol == AutomapWindow.UnexploredSymbol)
        {
            return;
        }
        var screenColumn = AutomapWindow.ScreenColumn + column;
        var screenRow = AutomapWindow.ScreenRow + row;
        if (atlas is null)
        {
            // PORT DEFECT: without 8x8 file 202 (the synthetic map) the
            // symbols are drawn as text: an arrow letter, '#' for a cell
            // with any wall, '.' for an open one.
            var text = symbol < AutomapWindow.WallSymbolBase
                ? "NESW"[symbol - AutomapWindow.ArrowSymbolBase].ToString()
                : symbol == AutomapWindow.WallSymbolBase ? "." : "#";
            screen.Write(screenColumn, screenRow, 10, 0, text);
            return;
        }
        spriteBatch.Draw(
            atlas,
            new Rectangle(
                screenColumn * MonoGameTextScreen.CharacterWidth,
                screenRow * MonoGameTextScreen.CharacterHeight,
                MonoGameTextScreen.CharacterWidth,
                MonoGameTextScreen.CharacterHeight),
            new Rectangle(
                (symbol - AutomapWindow.SymbolSetFirst) *
                    MonoGameTextScreen.CharacterWidth,
                0,
                MonoGameTextScreen.CharacterWidth,
                MonoGameTextScreen.CharacterHeight),
            Color.White);
    }

    private void DrawViewport(
        SpriteBatch spriteBatch,
        MonoGameTextScreen screen,
        ExplorationSession session)
    {
        var view = viewport.Build(
            session.Map,
            session.Ecl.CurrentEclId is 0 or 80);
        if (DrawWallArtwork(
                spriteBatch,
                session,
                view))
        {
            return;
        }

        // SOURCE DEFECT (C# requirement): view3d.pas:Display3DMapView (275-) draws the backdrop and then walls from the symbols of the
        // wall-set slots, which a script fills with LoadWallSet (view3d.pas:56). Before the script has loaded them (the first screen of
        // the opening script) the slots hold whatever the game left in memory, which C# cannot read; the port draws the backdrop only.
        // This replaces demonstration scaffolding (2026-12-19) that wrote '#' characters in the 3D window, which the original never shows.
    }

    private bool DrawWallArtwork(
        SpriteBatch spriteBatch,
        ExplorationSession session,
        ExplorationViewport view)
    {
        var drew = false;
        foreach (var slice in view.Slices)
        {
            drew |= DrawWallSlice(spriteBatch, session, slice);
        }
        return drew;
    }

    private bool DrawWallSlice(
        SpriteBatch spriteBatch,
        ExplorationSession session,
        ExplorationWallSlice slice)
    {
        var (wallType, form, _, _) = slice;
        if (wallType is < 1 or > 15)
        {
            return false;
        }
        var slot = (wallType - 1) / 5;
        var definition = session.WallSets[slot];
        if (definition is null)
        {
            return false;
        }

        var source = definition.Blocks[0];
        var sourceRow = ((wallType - 1) % 5) * 156;
        var drew = false;
        for (var row = 0; row < DungeonViewTables.SliceRows[form]; row++)
        {
            for (var column = 0;
                 column < DungeonViewTables.SliceColumns[form];
                 column++)
            {
                var symbolIndex =
                    DungeonViewTables.SliceSymbolStart[form] +
                    row * DungeonViewTables.SliceColumns[form] +
                    column;
                var viewX = slice.Column + column;
                var viewY = slice.Row + row;
                if (viewX is < 0 or > 10 ||
                    viewY is < 0 or > 10)
                {
                    continue;
                }
                var symbol = (int)source[
                    sourceRow + symbolIndex];
                if (!WallSymbolResolver.TryResolve(
                        (byte)symbol,
                        definition.SymbolShift,
                        out var symbolSet,
                        out var frame))
                {
                    continue;
                }
                var atlas = symbolSet == 0
                    ? CommonWallAtlas()
                    : WallAtlas(
                        symbolSet - 1,
                        session.WallSymbols[symbolSet - 1]);
                if (atlas is null)
                {
                    continue;
                }

                spriteBatch.Draw(
                    atlas,
                    new Rectangle(
                        (ViewInsetColumn + viewX) *
                        MonoGameTextScreen.CharacterWidth,
                        (ViewInsetRow + viewY) *
                        MonoGameTextScreen.CharacterHeight,
                        MonoGameTextScreen.CharacterWidth,
                        MonoGameTextScreen.CharacterHeight),
                    new Rectangle(
                        frame * MonoGameTextScreen.CharacterWidth,
                        0,
                        MonoGameTextScreen.CharacterWidth,
                        MonoGameTextScreen.CharacterHeight),
                    Color.White);
                drew = true;
            }
        }
        return drew;
    }

    private static DaxPicture? LoadAutomapSymbols(
        Func<byte, DaxPicture>? symbolLoader)
    {
        if (symbolLoader is null)
        {
            return null;
        }
        try
        {
            return symbolLoader(AutomapWindow.SymbolFileId);
        }
        catch (KeyNotFoundException)
        {
            return null;
        }
    }

    // Set 4 holds symbols 256-295 (sym8x8.pas:Put8x8Sym, line 76); the
    // automap uses the arrows 256-259 and the walls 260-275.
    private Texture2D? AutomapAtlas()
    {
        const int frameCount =
            AutomapWindow.WallSymbolBase + 16 -
            AutomapWindow.SymbolSetFirst;
        if (automapSymbols is null ||
            automapSymbols.Frames.Count < frameCount)
        {
            return null;
        }
        return automapAtlas ??= RenderSymbolAtlas(
            automapSymbols,
            frameCount);
    }

    private Texture2D? CommonWallAtlas()
    {
        if (commonWallSymbols is null ||
            commonWallSymbols.Frames.Count < 45)
        {
            return null;
        }
        if (commonWallAtlas is not null)
        {
            return commonWallAtlas;
        }

        commonWallAtlas = RenderSymbolAtlas(
            commonWallSymbols,
            frameCount: 45);
        return commonWallAtlas;
    }

    private Texture2D? WallAtlas(
        int slot,
        DaxPicture? symbols)
    {
        if (symbols is null ||
            symbols.Frames.Count < 70)
        {
            return null;
        }
        if (ReferenceEquals(
                wallSymbolSources[slot],
                symbols))
        {
            return wallAtlases[slot];
        }

        wallAtlases[slot]?.Dispose();
        var atlas = RenderSymbolAtlas(symbols, frameCount: 70);
        wallSymbolSources[slot] = symbols;
        wallAtlases[slot] = atlas;
        return atlas;
    }

    private Texture2D RenderSymbolAtlas(
        DaxPicture symbols,
        int frameCount)
    {
        var pixels = new Color[frameCount * 8 * 8];
        for (var frame = 0; frame < frameCount; frame++)
        {
            var source = symbols.Frames[frame];
            for (var y = 0; y < 8; y++)
            {
                for (var x = 0; x < 8; x++)
                {
                    var color = source[y * 8 + x];
                    pixels[
                        y * frameCount * 8 +
                        frame * 8 +
                        x] = color == 13
                            ? Color.Transparent
                            : EgaPalette.Color(color);
                }
            }
        }
        var atlas = new Texture2D(
            graphics ??
                throw new InvalidOperationException(
                    "Exploration has not been initialized."),
            frameCount * 8,
            8);
        atlas.SetData(pixels);
        return atlas;
    }

    private void DrawScenePicture(
        SpriteBatch spriteBatch,
        ExplorationSession session,
        int? x = null,
        int? y = null)
    {
        if (session.ScenePicture is null)
        {
            scenePicture?.Dispose();
            scenePicture = null;
            scenePictureSource = null;
            DrawPortrait(spriteBatch, session);
            return;
        }
        if (!ReferenceEquals(
                scenePictureSource,
                session.ScenePicture))
        {
            scenePicture?.Dispose();
            scenePicture = MonoGamePresentationHelpers.RenderPicture(
                graphics ??
                    throw new InvalidOperationException(
                        "Exploration has not been initialized."),
                session.ScenePicture);
            scenePictureSource = session.ScenePicture;
        }

        var sourceColumn =
            session.ScenePicture.PixelWidth == 38 * 8 &&
            session.ScenePicture.Height == 120
                ? 1
                : 3;
        var sourceRow = sourceColumn;
        spriteBatch.Draw(
            scenePicture,
            new Rectangle(
                x ?? sourceColumn *
                    MonoGameTextScreen.CharacterWidth,
                y ?? sourceRow *
                    MonoGameTextScreen.CharacterHeight,
                session.ScenePicture.PixelWidth,
                session.ScenePicture.Height),
            new Rectangle(
                session.ScenePictureFrame *
                    session.ScenePicture.PixelWidth,
                0,
                session.ScenePicture.PixelWidth,
                session.ScenePicture.Height),
            Color.White);
    }

    /// <summary>
    /// The shown portrait (portrait.pas:DisplayPortraitBufs, lines
    /// 220-227): Blit.ShowPic draws the head opaque at cell 3,3 and the
    /// body at cell 3,8 (lines 90-102; blit.pas:ShowPic, lines 741-798,
    /// ignoring the pictures' origins). A missing slot draws nothing.
    /// </summary>
    private void DrawPortrait(
        SpriteBatch spriteBatch,
        ExplorationSession session)
    {
        if (!session.PortraitShown)
        {
            DisposePortraitTextures();
            return;
        }
        DrawPortraitPart(
            spriteBatch,
            session.PortraitHead,
            ref portraitHeadTexture,
            ref portraitHeadSource,
            3);
        DrawPortraitPart(
            spriteBatch,
            session.PortraitBody,
            ref portraitBodyTexture,
            ref portraitBodySource,
            3 + 5);
    }

    private void DrawPortraitPart(
        SpriteBatch spriteBatch,
        DaxPicture? picture,
        ref Texture2D? texture,
        ref DaxPicture? source,
        int row)
    {
        if (picture is null)
        {
            texture?.Dispose();
            texture = null;
            source = null;
            return;
        }
        if (!ReferenceEquals(source, picture))
        {
            texture?.Dispose();
            texture = MonoGamePresentationHelpers.RenderPicture(
                graphics ??
                    throw new InvalidOperationException(
                        "Exploration has not been initialized."),
                picture);
            source = picture;
        }
        spriteBatch.Draw(
            texture,
            new Rectangle(
                3 * MonoGameTextScreen.CharacterWidth,
                row * MonoGameTextScreen.CharacterHeight,
                picture.PixelWidth,
                picture.Height),
            new Rectangle(0, 0, picture.PixelWidth, picture.Height),
            Color.White);
    }

    private void DisposePortraitTextures()
    {
        portraitHeadTexture?.Dispose();
        portraitHeadTexture = null;
        portraitHeadSource = null;
        portraitBodyTexture?.Dispose();
        portraitBodyTexture = null;
        portraitBodySource = null;
    }

    private bool Pressed(
        KeyboardState _,
        Keys key) =>
        input.IsPressed(key);

    /// <summary>
    /// The ECL horizontal menu on row 24 (menucore.pas:DisplayOption,
    /// lines 182-197): the highlighted option inverse, hotkeys in white,
    /// the rest in the menu color.
    /// </summary>
    /// <summary>
    /// WHO's bottom row: charhlp.pas:SelectChar, line 1704,
    /// MenuHorizontal(query + ' ', 'Select', LightMagenta, LightGreen,
    /// White, ...), with its only option highlighted.
    /// </summary>
    private bool DrawCharacterPick(
        MonoGameTextScreen screen,
        ExplorationSession session)
    {
        if (session.CharacterPickMenu is not { } menu)
        {
            return false;
        }
        DrawScriptMenu(screen, menu, 0);
        return true;
    }

    // menucore.pas:MenuHorizontal's row for a script menu, drawn as DrawMapMenu draws.
    private void DrawScriptMenu(MonoGameTextScreen screen, ScriptMenuSelect menu, int selection)
    {
        if (MenuCanvas is { } canvas && MenuText is { } text)
        {
            menu.Draw(canvas, text, selection);
            menuRegions.Add(BottomMenuRow);
            return;
        }
        screen.Write(0, 24, 10, 0, menu.Query + menu.Text);
    }

    /// <summary>A newly pressed letter or digit, as its character.</summary>
    private char? PressedHotkey(KeyboardState keyboard)
    {
        for (var key = Keys.A; key <= Keys.Z; key++)
        {
            if (Pressed(keyboard, key))
            {
                return (char)('A' + (key - Keys.A));
            }
        }
        for (var digit = 0; digit <= 9; digit++)
        {
            if (Pressed(keyboard, Keys.D0 + digit) ||
                Pressed(keyboard, Keys.NumPad0 + digit))
            {
                return (char)('0' + digit);
            }
        }
        return null;
    }

    private void ConsumeServiceEntries()
    {
        if (session!.ConsumeCampEntry())
        {
            CampRequested = true;
        }
        if (session.ConsumeMainMenuEntry())
        {
            MainMenuRequested = true;
        }
    }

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

    private static string Truncate(
        string value,
        int length) =>
        value.Length <= length
            ? value
            : value[..length];

    private void DrawViewFrame(
        SpriteBatch spriteBatch,
        MonoGameTextScreen screen) =>
        frameRenderer.DrawViewFrame(
            spriteBatch,
            screen,
            session!.TopJunctions.First,
            session.TopJunctions.Second,
            session.TopJunctions.Third);

    private void DrawRowDivider(
        SpriteBatch spriteBatch,
        MonoGameTextScreen screen) =>
        frameRenderer.DrawRowDivider(
            spriteBatch,
            screen,
            session!.TopJunctions.First,
            session.TopJunctions.Second,
            session.TopJunctions.Third);
}
