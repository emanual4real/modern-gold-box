using ChampionsOfKrynn.Presentation.Frames;
using ModernGoldBox.Emulation.Audio.Effects;
using ChampionsOfKrynn.Formats.Presentation;
using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Core.Combat;
using Microsoft.Xna.Framework;
using ModernGoldBox.Core;
using ModernGoldBox.Core.Combat;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using ModernGoldBox.MonoGame;
using ModernGoldBox.Presentation;
using ChampionsOfKrynn.Audio;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Developer;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Formats.Items;
using ChampionsOfKrynn.Presentation.Developer;
using ChampionsOfKrynn.Presentation.Combat;
using ChampionsOfKrynn.Presentation.MainMenu;

namespace ChampionsOfKrynn.MonoGame;

public sealed class KrynnGame : GoldBoxHost
{
    private readonly CombatStartPause combatStartPause = new();
    private readonly MonoGameMainMenu menu;
    private readonly MonoGameExploration exploration;
    private readonly MonoGameCamp camp;
    private readonly MonoGameFight combat;
    // Quick-fight magic, kept from fight to fight.
    private readonly QuickFightMagic quickFightMagic = new();
    private readonly MonoGamePostCombat postCombat;
    private readonly MonoGameShop shop;
    private readonly MonoGameExplorationStart? explorationStart;
    private readonly MonoGameExplorationStart? demoExplorationStart;
    private readonly MonoGameTitleSequence titleSequence;
    private SoundEffectsOutput? soundSink;
    private SoundCommandSession? soundSession;
    private readonly TitleMusicData? titleMusicData;
    private readonly SoundCard soundCard;
    private MonoGameTitleMusic? titleMusic;
    private readonly CampSession? loadedCamp;
    private readonly string? saveDirectory;
    private readonly GamePointer pointer;
    private readonly bool developerUnlocked;
    private readonly bool skipCopyProtection;
    private readonly ChampionsFrames journalFrames;
    // Its own layer, so that the question leaves nothing behind in the shared menus' canvas.
    private readonly CanvasLayer journalLayer = new();
    private JournalCheckScreen? journalCheck;
    private bool journalPassed;
    private readonly MonoGameDeveloperConsole? developerConsole;

    public KrynnGame(
        byte[]? gameFont = null,
        IReadOnlyList<DaxPicture>? titlePictures = null,
        MonoGameExplorationStart? explorationStart = null,
        MonoGameExplorationStart? demoExplorationStart = null,
        DaxPicture? borderSymbols = null,
        CampSession? loadedCamp = null,
        string? saveDirectory = null,
        Func<byte, DaxPicture>? campPictureLoader = null,
        bool developerUnlocked = false,
        double combatPresentationSlowdown = 1,
        TitleMusicData? titleMusicData = null,
        SoundCard soundCard = SoundCard.AdLib,
        bool skipCopyProtection = false)
        : base("Champions of Krynn", "champions-of-krynn", gameFont)
    {
        // The shared menus (ModernGoldBox.Presentation.Menus) draw into a canvas; CoK's own screens draw through the text grid.
        // Decided 2026-12-24 (user): CoK moves onto the shared menus (docs/dev/krynn/dkk/compare/menucore.md). A menu caller draws into
        // MenuCanvas, and the regions named by the main menu's SharedMenuRegions show over the text grid.
        MenuLayer = new CanvasLayer();
        MenuText = GameFont is { } font && font.Length == CanvasText.GlyphCount * CanvasText.CellSize
            ? new CanvasText(font)
            : null;
        this.developerUnlocked = developerUnlocked;
        this.skipCopyProtection = skipCopyProtection;
        journalFrames = new ChampionsFrames(borderSymbols);
        titleSequence = new(titlePictures, MenuText, borderSymbols);
        this.titleMusicData = titleMusicData;
        this.soundCard = soundCard;
        this.explorationStart = explorationStart;
        this.demoExplorationStart = demoExplorationStart;
        this.loadedCamp = loadedCamp;
        this.saveDirectory = saveDirectory;
        pointer = new GamePointer(new MouseSettings(
            MonoGamePresentationHelpers.ResolveSaveDirectory(saveDirectory), "cok-settings.json"));
        menu = new(
            pointer,
            demoExplorationStart is not null,
            borderSymbols,
            saveDirectory,
            explorationStart?.ItemCatalog,
            explorationStart?.CombatSprites,
            MenuLayer.Canvas,
            MenuText)
        {
            DeveloperUnlocked = developerUnlocked,
        };
        exploration = new(borderSymbols)
        {
            DeveloperShortcuts = developerUnlocked,
        };
        camp = new(
            borderSymbols,
            campPictureLoader ??
            explorationStart?.PictureLoader ??
            demoExplorationStart?.PictureLoader,
            explorationStart?.ItemCatalog ??
            demoExplorationStart?.ItemCatalog,
            explorationStart?.CombatSprites ??
            demoExplorationStart?.CombatSprites,
            skipSaveRuleBookCheck: skipCopyProtection,
            menuCanvas: MenuLayer.Canvas,
            menuText: MenuText);
        combat = new(borderSymbols)
        {
            PresentationSlowdown = combatPresentationSlowdown,
        };
        shop = new(borderSymbols, MenuLayer.Canvas, MenuText);
        exploration.MenuCanvas = MenuLayer.Canvas;
        exploration.MenuText = MenuText;
        postCombat = new(
            borderSymbols,
            explorationStart?.PictureLoader ??
            demoExplorationStart?.PictureLoader,
            MenuLayer.Canvas,
            MenuText);
        if (developerUnlocked)
        {
            // Developer tool: not present in the Pascal source; gated like
            // cmpStr (modeinit.pas:10).
            developerConsole = new(new DeveloperConsoleSession(
                new DeveloperCommandExecutor(
                    explorationStart?.ItemCatalog ??
                    demoExplorationStart?.ItemCatalog ??
                    new BaseItemCatalog([]),
                    itemName: item => ItemDisplayNameService.Format(item)),
                DeveloperConsoleParty,
                "Not available here; use exploration, camp or the menu."));
        }
    }

    protected override void Initialize()
    {
        Window.TextInput += OnTextInput;
        base.Initialize();
    }

    protected override void LoadContent()
    {
        base.LoadContent();
        // Unimplemented: gameinit.pas:209-210, ClearBottomLine and
        // 'Loading...Please Wait' on row 24 while InitializeGame loads
        // the 8x8 sets and combat icons. The port loads before the first
        // frame is drawn.
        menu.Initialize(GraphicsDevice);
        titleSequence.Initialize();
        exploration.Initialize(GraphicsDevice);
        menu.Reset();
        if (loadedCamp is not null)
        {
            menu.LoadCamp(loadedCamp);
            menu.BeginLoadedAdventure();
            titleSequence.Skip();
        }
        StartSound();
    }

    protected override void Update(GameTime gameTime)
    {
        var keyboard = Keyboard.GetState();
        UpdateKeys(keyboard);
        if (KeyPresses.IsPressed(Keys.F8) &&
            soundSession is not null)
        {
            if (soundSession.Disabled)
            {
                soundSession.Disabled = false;
                soundSession.Start();
            }
            else
            {
                soundSession.Send(0);
                soundSession.Disabled = true;
            }

            if (titleMusic is not null)
            {
                titleMusic.Muted = soundSession.Disabled;
            }
        }
        if (UpdateDeveloperConsole(keyboard))
        {
            base.Update(gameTime);
            return;
        }
        try
        {
        if (titleSequence.Complete &&
            menu.IsDemo &&
            (KeyPresses.IsPressed(Keys.Escape) ||
             KeyPresses.IsPressed(Keys.Q)))
        {
            // PORT DEFECT: in the source the demo reads no keys
            // (gameio.pas:149-150) and ends only with its script. The
            // port lets Escape or Q leave it from any demo screen, on the
            // user's instruction (2026-12-20).
            combat.Reset();
            exploration.Reset();
            menu.ReturnFromDemo(keyboard);
            titleSequence.Restart(keyboard, pointer.GetState());
            return;
        }
        if (!titleSequence.Complete)
        {
            titleSequence.Update(gameTime, keyboard, pointer.GetState());
            if (titleSequence.Complete)
            {
                menu.Reset(keyboard);
            }
        }
        else if (combat.Started)
        {
            combat.Update(gameTime, keyboard, pointer.GetState(), FrameBounds());
            if (combat.ReturnRequested)
            {
                exploration.SetCombatGameDelay(
                    combat.GameDelay);
                exploration.SetCombatAttackedAlly(
                    combat.SessionAttackedAlly);
                menu.EnterPostCombat();
                if (menu.IsDemo)
                {
                    var outcome = combat.Result.Outcome.Outcome;
                    var sourceResult = PostCombatResolver.GetSourceCombatResult(
                        exploration.CombatParty,
                        combat.Combatants,
                        duel: false,
                        reviveZone: false,
                        demo: true);
                    menu.CompletePostCombat(outcome, keyboard);
                    exploration.ResolveCombat(
                        outcome,
                        sourceResult,
                        PostCombatResolver.CountDefeatedCreatures(combat.Combatants),
                        PostCombatResolver.ShouldRaiseBankFlag(
                            exploration.CombatParty, combat.Combatants),
                        demo: true);
                    combat.Reset();
                    // eclvm.pas:GameLoop, lines 2082-2087: the demo ends
                    // when its script has run to the end (the party is
                    // removed then), not at the lost battle; ECL2 57 goes
                    // on after the combat with its closing scene.
                    if (exploration.SceneCompleted)
                    {
                        exploration.Reset();
                        menu.ReturnFromDemo(keyboard);
                        titleSequence.Restart(keyboard, pointer.GetState());
                    }
                    return;
                }
                postCombat.Start(
                    exploration.CombatParty,
                    combat.Result,
                    combat.Combatants,
                    keyboard,
                    exploration.CombatReviveZone,
                    exploration.CombatDuel,
                    exploration.CombatSuppressesLootItems,
                    exploration.ItemCatalog,
                    exploration.CombatWithholdsExperience,
                    exploration.ConsumeCombatTreasure(),
                    exploration.TopJunctions,
                    exploration.CombatGameDelay,
                    exploration.RobeMoon);
                combat.Reset();
            }
            return;
        }
        else if (shop.Started)
        {
            shop.Update(gameTime, keyboard, pointer.GetState(), FrameBounds());
            if (shop.ExitRequested)
            {
                var pool = shop.Pool;
                var temple = shop.IsTemple;
                shop.Reset();
                if (temple)
                {
                    exploration.CompleteTemple(pool);
                }
                else
                {
                    exploration.CompleteShop(pool);
                }
                exploration.SuppressHeldInput(keyboard);
            }
            return;
        }
        else if (postCombat.Started)
        {
            postCombat.Update(gameTime, keyboard, pointer.GetState(), FrameBounds());
            if (postCombat.ReturnRequested)
            {
                var outcome = postCombat.Outcome;
                exploration.ResolveCombat(
                    outcome,
                    postCombat.SourceCombatResult,
                    postCombat.MonstersDefeated,
                    postCombat.BankFlagRaised);
                menu.CompletePostCombat(outcome, keyboard);
                postCombat.Reset();
                // The key that closed this screen is still down; the map
                // menu would take it as its own (E leaves the move menu).
                exploration.SuppressHeldInput(keyboard);
                if (outcome == CombatOutcome.PlayerDefeat)
                {
                    exploration.Reset();
                }
            }
            return;
        }
        else if (menu.AdventureRequested && !skipCopyProtection && !journalPassed && !menu.IsDemo)
        {
            UpdateJournalCheck();
        }
        else if (menu.AdventureRequested)
        {
            if (!exploration.CombatRequested)
            {
                // A pause begun for a combat no longer asked for.
                combatStartPause.Reset();
            }
            if (!exploration.Started)
            {
                exploration.Start(
                    menu.CampSession,
                    menu.IsDemo
                        ? demoExplorationStart
                        : explorationStart,
                    menu.IsDemo);
                exploration.SuppressHeldInput(keyboard);
                return;
            }
            if (exploration.PartyDefeated)
            {
                exploration.Reset();
                if (menu.IsDemo)
                {
                    menu.ReturnFromDemo(keyboard);
                    titleSequence.Restart(keyboard, pointer.GetState());
                }
                else
                {
                    menu.ReturnAfterPartyDefeat(keyboard);
                // fixmain.pas:105-118: the main loop goes round, so the next party is asked again.
                journalPassed = false;
                }
                return;
            }
            if (camp.MapCommandActive)
            {
                // explore.pas, lines 346-353: Camp.NoncombatCastMenu or
                // ViewChar.ViewCharMenu runs over the map, and the map
                // menu shows again after it.
                camp.Update(gameTime, keyboard);
                if (camp.MapCommandFinished)
                {
                    var redraw = camp.MapCommandRedraw;
                    camp.Reset();
                    exploration.ReturnToMapMenu(redraw, keyboard);
                }
                return;
            }
            if (exploration.CampScreenRequest is { } campScreen)
            {
                exploration.AcknowledgeCampScreenRequest();
                camp.StartMapCommand(
                    campScreen,
                    menu.CampSession,
                    exploration.DrawCastBackdrop,
                    () => exploration.PositionAndTime);
                camp.SuppressHeldInput(keyboard);
                return;
            }
            if (exploration.CampRequested)
            {
                exploration.AcknowledgeCamp();
                menu.EnterCamp();
                camp.Start(
                    menu.CampSession,
                    saveDirectory,
                    exploration.ScenePictureShown);
                camp.SuppressHeldInput(keyboard);
                return;
            }
            if (exploration.MainMenuRequested)
            {
                exploration.AcknowledgeMainMenu();
                var trainingMask = exploration.TrainingMask;
                exploration.Reset();
                menu.ReturnFromActiveAdventure(trainingMask);
                return;
            }
            if (exploration.TypeTextBeforeCombat(gameTime, keyboard))
            {
                return;
            }
            if (exploration.ShopRequested)
            {
                var catalog = exploration.ItemCatalog ??
                    throw new InvalidOperationException(
                        "The shop requires an injected item catalog.");
                var (stock, priceLevel) = exploration.BeginShop();
                shop.Start(
                    exploration.CombatParty,
                    stock,
                    priceLevel,
                    catalog,
                    keyboard,
                    exploration.TopJunctions,
                    exploration.CombatGameDelay);
                return;
            }
            if (exploration.TempleRequested)
            {
                // eclvm.pas:EclCombat, lines 937-942.
                var catalog = exploration.ItemCatalog ??
                    throw new InvalidOperationException(
                        "The temple requires an injected item catalog.");
                exploration.BeginTemple();
                shop.StartTemple(
                    exploration.CombatParty,
                    catalog,
                    keyboard,
                    exploration.TopJunctions,
                    exploration.CombatGameDelay);
                return;
            }
            if (exploration.PostCombatOnlyRequested)
            {
                // eclvm.pas:EclCombat, lines 954-966: no monsters, so only
                // the post-combat treasure and summary run.
                menu.EnterCombat();
                menu.EnterPostCombat();
                postCombat.StartWithoutFight(
                    exploration.CombatParty,
                    keyboard,
                    exploration.CombatReviveZone,
                    exploration.CombatSuppressesLootItems,
                    exploration.ItemCatalog,
                    exploration.CombatWithholdsExperience,
                    exploration.ConsumeCombatTreasure(),
                    exploration.TopJunctions,
                    exploration.CombatGameDelay,
                    exploration.RobeMoon);
                return;
            }
            if (exploration.CombatRequested)
            {
                // combatst.pas:829-830: ClearBottomLine and pauseOnly over
                // the screen before the battle, before combat is set up.
                // No input is read meanwhile; the source discards keys
                // typed during it (lines 846-850).
                if (!combatStartPause.Active)
                {
                    combatStartPause.Begin(exploration.CombatGameDelay);
                    return;
                }
                if (!combatStartPause.Advance(
                        gameTime.ElapsedGameTime.TotalSeconds))
                {
                    return;
                }
                exploration.SetCombatAttackedAlly(false);
                menu.EnterCombat();
                // combatst.pas:839: combat setup drops the acid pools
                // created outside combat. The no-monster path above skips
                // combat setup (eclvm.pas:954-966), so it keeps them.
                menu.CampSession.BeginCombat();
                var sprites = exploration.CombatSprites;
                combat.Start(
                    new ChampionsEncounterSetup(
                        exploration.CombatParty,
                        exploration.CombatEncounter,
                        exploration.CreatureCatalog ??
                            throw new InvalidOperationException(
                                "Combat requires an injected creature catalog."),
                        exploration.ItemCatalog ??
                            throw new InvalidOperationException(
                                "Combat requires an injected item catalog."),
                        new SystemRandom())
                    {
                        Map = exploration.CombatMapState,
                        Overland = exploration.CombatOverland,
                        OverlandFacing = exploration.CombatOverlandFacing,
                        HostileMoraleBase = exploration.CombatMorale,
                        PartyMovementModifier = exploration.CombatMovementModifier,
                        AntiMagic = exploration.CombatAntiMagic,
                        ZoneThac0 = exploration.CombatThac0Modifiers,
                        RobeMoon = exploration.RobeMoon,
                        Clock = exploration.Clock,
                        QuickFightMagic = quickFightMagic,
                        DemoMode = menu.IsDemo,
                    },
                    new ChampionsCombatPictures
                    {
                        Head = sprites?.HeadLoader,
                        Body = sprites?.BodyLoader,
                        Monster = sprites?.EnemyLoader,
                        Sprite = sprites?.GenericLoader,
                        DungeonTiles = exploration.DungeonCombatTiles,
                        WildernessTiles = exploration.WildernessCombatTiles,
                        RandomTiles = exploration.RandomCombatTiles,
                    },
                    MenuText ?? throw new InvalidOperationException("Combat requires the game's font."),
                    keyboard,
                    exploration.CombatGameDelay,
                    developerUnlocked,
                    exploration.TopJunctions,
                    exploration.AdvanceTopJunctions);
                return;
            }
            exploration.Update(gameTime, keyboard, pointer.GetState(), FrameBounds());
            if (exploration.ExitRequested ||
                (menu.IsDemo && exploration.SceneCompleted))
            {
                if (menu.IsDemo)
                {
                    exploration.Reset();
                    menu.ReturnFromDemo(keyboard);
                    titleSequence.Restart(keyboard, pointer.GetState());
                }
                else
                {
                    menu.Quit();
                }
            }
        }
        else if (menu.CampActive)
        {
            if (!camp.Started)
            {
                camp.Start(
                    menu.CampSession,
                    saveDirectory,
                    exploration.ScenePictureShown);
                camp.SuppressHeldInput(keyboard);
            }
            var campMouse = pointer.GetState();
            var (campX, campY, campWidth, campHeight) = FrameBounds();
            camp.Update(gameTime, keyboard, campMouse, campX, campY, campWidth, campHeight);
            if (camp.QuitRequested)
            {
                Exit();
            }
            else if (camp.ExitRequested)
            {
                var interrupted = camp.RestInterrupted;
                // PORT DEFECT: an interrupted camp ends inside a sub-menu
                // (rest, fix, magic) whose shared horizontalChoice the
                // port does not track, so the map keeps its highlight
                // (camp.pas:1137-1197).
                var highlight = interrupted
                    ? null
                    : camp.CommandHighlight;
                menu.LeaveCamp();
                camp.Leave();
                camp.Reset();
                // camp.pas:1191-1197, then eclvm.pas:EnterCamp, lines
                // 1776-1784: the camp-interrupted script runs the epilogue
                // once it ends.
                exploration.ReturnFromCamp(highlight);
                if (interrupted)
                {
                    exploration.RunCampInterrupted();
                }
                else
                {
                    exploration.EndCamp();
                }
            }
        }
        else
        {
            var mouse = pointer.GetState();
            var (displayX, displayY, displayWidth, displayHeight) =
                FrameBounds();
            menu.Update(
                gameTime,
                keyboard,
                mouse,
                displayX,
                displayY,
                displayWidth,
                displayHeight);
        }
        if (menu.ExitRequested)
        {
            Exit();
        }
        base.Update(gameTime);
        }
        catch (Exception exception) when (
            menu.IsDemo &&
            IsRecoverableDemoFailure(exception))
        {
            combat.Reset();
            exploration.Reset();
            menu.RecoverFromDemo(keyboard, exception);
            base.Update(gameTime);
        }
    }

    private void OnTextInput(object? sender, TextInputEventArgs args)
    {
        if (developerConsole is { IsOpen: true })
        {
            developerConsole.OnTextInput(sender, args);
            return;
        }
        if (journalCheck is not null)
        {
            // Enter, Backspace and Escape are read in UpdateJournalCheck.
            if (args.Character is >= ' ' and <= 'z')
            {
                journalCheck.PressKey(journalLayer.Canvas, args.Character, extended: false);
            }

            return;
        }

        menu.OnTextInput(sender, args);
        exploration.OnTextInput(sender, args);
        camp.OnTextInput(sender, args);
    }

    // fixmain.pas:114-118: after the main menu, CopyProtection; a miss three times leaves the game.
    // DECIDED (user, 2026-12-24): developer.skipCopyProtection leaves it out. It is also asked when a saved game is loaded from the
    // command line; the source always asks after MainMenu.
    private void UpdateJournalCheck()
    {
        if (journalCheck is null)
        {
            var random = new SystemRandom();
            journalCheck = new(
                MenuText ?? throw new InvalidOperationException("The journal question requires the game's font."),
                () => JournalTable.Choose(random),
                journalFrames.DrawWindowFrame);
            journalCheck.Start(journalLayer.Canvas);
            return;
        }

        var key = KeyPresses.IsPressed(Keys.Enter) ? '\r'
            : KeyPresses.IsPressed(Keys.Back) ? '\b'
            : KeyPresses.IsPressed(Keys.Escape) ? '\u001b'
            : default;
        if (key == default || journalCheck.PressKey(journalLayer.Canvas, key, extended: false) is not { } passed)
        {
            return;
        }

        journalCheck = null;
        journalPassed = passed;
        if (!passed)
        {
            Exit();
        }
    }

    /// <summary>
    /// Toggles and updates the developer console. Returns true while it is
    /// open, so the game pauses and screens get no input.
    /// </summary>
    private bool UpdateDeveloperConsole(KeyboardState keyboard)
    {
        if (developerConsole is null)
        {
            return false;
        }
        var wasOpen = developerConsole.IsOpen;
        if (KeyPresses.IsPressed(MonoGameDeveloperConsole.ToggleKey))
        {
            if (wasOpen)
            {
                developerConsole.Close();
            }
            else
            {
                developerConsole.Open(keyboard);
                return true;
            }
        }
        else if (wasOpen)
        {
            developerConsole.Update(keyboard);
        }
        if (!wasOpen)
        {
            return false;
        }
        if (developerConsole.IsOpen)
        {
            return true;
        }
        // Keys held when the console closes must not reach the screen.
        menu.SuppressHeldInput(keyboard);
        if (exploration.Started)
        {
            exploration.SuppressHeldInput(keyboard);
        }
        if (camp.Started)
        {
            camp.SuppressHeldInput(keyboard);
        }
        return true;
    }

    // The console edits the live party only where every screen shares the
    // camp session's party: the main menu, exploration and camp. Combat,
    // shops and post-combat copy or stage character state, so they are
    // excluded for now.
    private Party? DeveloperConsoleParty() =>
        !titleSequence.Complete ||
        combat.Started ||
        shop.Started ||
        postCombat.Started
            ? null
            : menu.CampSession.Party;

    private static bool IsRecoverableDemoFailure(
        Exception exception) =>
        exception is IOException or
            UnauthorizedAccessException or
            EndOfStreamException or
            InvalidDataException or
            FormatException or
            KeyNotFoundException or
            OverflowException or
            ArgumentException or
            InvalidOperationException;

    /// <summary>The canvas the shared menus draw into.</summary>
    public CanvasLayer MenuLayer { get; }

    public IndexedCanvas MenuCanvas => MenuLayer.Canvas;

    /// <summary>The font for the shared menus; null when the game was started without its font.</summary>
    public CanvasText? MenuText { get; }

    protected override void DrawFrame(SpriteBatch spriteBatch)
    {
        try
        {
            if (journalCheck is not null)
            {
                Screen.Clear();
            }
            else if (titleSequence.Complete && combat.Started)
            {
                // The fight is drawn on its own canvas, over the text grid.
                Screen.Clear();
            }
            else if (titleSequence.Complete && shop.Started)
            {
                shop.Draw(
                    spriteBatch,
                    Screen,
                    batch => exploration.DrawShopBackdrop(batch, Screen));
            }
            else if (titleSequence.Complete && postCombat.Started)
            {
                postCombat.Draw(spriteBatch, Screen);
            }
            else if (titleSequence.Complete && menu.CampActive)
            {
                camp.Draw(spriteBatch, Screen);
            }
            else if (titleSequence.Complete &&
                     menu.AdventureRequested &&
                     camp.MapCommandActive)
            {
                camp.Draw(spriteBatch, Screen);
            }
            else if (titleSequence.Complete && menu.AdventureRequested)
            {
                exploration.Draw(spriteBatch, Screen);
                if (combatStartPause.Active &&
                    exploration.CombatRequested)
                {
                    // DECIDED: user override. combatst.pas, lines
                    // 829-831, pauses on a clear row 24 and then prints the
                    // line, which DOS shows while it loads the battle; the
                    // port shows it for the pause.
                    BottomLine.Clear(Screen);
                    Screen.Write(
                        0,
                        BottomLine.Row,
                        CombatOpeningLine.Color,
                        0,
                        CombatOpeningLine.Text);
                }
            }
            else if (titleSequence.Complete)
            {
                menu.Draw(spriteBatch, Screen);
            }
            else
            {
                Screen.Clear();
            }
        }
        catch (Exception exception) when (
            menu.IsDemo &&
            IsRecoverableDemoFailure(exception))
        {
            combat.Reset();
            exploration.Reset();
            menu.RecoverFromDemo(Keyboard.GetState(), exception);
            menu.Draw(spriteBatch, Screen);
        }
        try
        {
            Screen.Draw(spriteBatch);
            if (journalCheck is not null)
            {
                journalLayer.DrawRegion(GraphicsDevice, spriteBatch, 0, 0, journalLayer.Canvas.Width, journalLayer.Canvas.Height);
            }
            else if (titleSequence.Complete && combat.Started)
            {
                combat.Draw(GraphicsDevice, spriteBatch);
            }
            else if (titleSequence.Complete)
            {
                // The shared menus' parts of the frame, over the text grid (the rest of the canvas is not shown).
                foreach (var (x, y, width, height, transparent) in
                    shop.Started ? shop.SharedMenuRegions :
                    postCombat.Started ? postCombat.SharedMenuRegions :
                    menu.CampActive ? camp.SharedMenuRegions :
                    menu.AdventureRequested && !camp.MapCommandActive ? exploration.SharedMenuRegions : menu.SharedMenuRegions)
                {
                    MenuLayer.DrawRegion(GraphicsDevice, spriteBatch, x, y, width, height, transparent);
                }
            }
            else
            {
                titleSequence.Draw(GraphicsDevice, spriteBatch);
            }
            // intro.pas:99 hides the mouse for the introduction.
            DrawPointer(spriteBatch, pointer.On && titleSequence.Complete);
            developerConsole?.Draw(spriteBatch, Screen);
        }
        catch (Exception exception) when (
            menu.IsDemo &&
            IsRecoverableDemoFailure(exception))
        {
            combat.Reset();
            exploration.Reset();
            menu.RecoverFromDemo(
                Keyboard.GetState(),
                exception);
            Screen.Clear();
            menu.Draw(spriteBatch, Screen);
            Screen.Draw(spriteBatch);
        }
    }

    protected override void UnloadContent()
    {
        if (soundSession is { Active: true })
        {
            soundSession.Send(255);
        }
        soundSink?.Dispose();
        soundSink = null;
        soundSession = null;
        titleSequence.AttachMusic(null);
        titleMusic?.Dispose();
        titleMusic = null;
        Window.TextInput -= OnTextInput;
        MenuLayer.Dispose();
        journalLayer.Dispose();
        titleSequence.Dispose();
        exploration.Dispose();
        combat.Dispose();
        menu.Dispose();
        camp.Dispose();
        shop.Dispose();
        postCombat.Dispose();
        base.UnloadContent();
    }

    private void StartSound()
    {
        // sounddrv.pas:52-74 and intro.pas:100: with the sound mode OFF there
        // are no effects and no title music.
        var effectsMode = soundCard.EffectsMode();
        if (effectsMode == SoundMode.Off)
        {
            return;
        }

        try
        {
            soundSink = new(
                KrynnSoundDriver.CreatePlayer(
                    effectsMode),
                KrynnSoundDriver.Commands);
            soundSession = new(
                effectsMode,
                soundSink);
            soundSession.Start();
            exploration.SetSoundCommand(
                soundSession.Send);
            combat.SetSoundCommand(
                soundSession.Send);
            camp.SetSoundCommand(
                soundSession.Send);
            if (titleMusicData is not null)
            {
                titleMusic = new(titleMusicData);
                titleSequence.AttachMusic(titleMusic);
            }
        }
        catch (Microsoft.Xna.Framework.Audio.NoAudioHardwareException exception)
        {
            Console.Error.WriteLine(
                $"Native audio is unavailable: {exception.Message}");
            titleSequence.AttachMusic(null);
            titleMusic?.Dispose();
            titleMusic = null;
            soundSink?.Dispose();
            soundSink = null;
            soundSession = null;
            exploration.SetSoundCommand(null);
            combat.SetSoundCommand(null);
            camp.SetSoundCommand(null);
        }
    }
}
