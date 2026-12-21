using ModernGoldBox.Emulation.Audio.Effects;
using ChampionsOfKrynn.Formats.Presentation;
using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Core.Combat;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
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

public sealed class KrynnGame : Game
{
    private readonly GraphicsDeviceManager graphics;
    private readonly MonoGameTextScreen screen = new();
    private readonly CombatStartPause combatStartPause = new();
    private readonly MonoGameMainMenu menu;
    private readonly MonoGameExploration exploration;
    private readonly MonoGameCamp camp;
    private readonly MonoGameCombat combat;
    private readonly MonoGamePostCombat postCombat;
    private readonly MonoGameShop shop;
    private readonly PixelDisplayLayout displayLayout = new();
    private readonly DisplayOptions displayOptions = new();
    private readonly InputEdgeTracker<Keys> displayInput =
        new();
    private readonly byte[]? gameFont;
    private readonly MonoGameExplorationStart? explorationStart;
    private readonly MonoGameExplorationStart? demoExplorationStart;
    private readonly MonoGameTitleSequence titleSequence;
    private SpriteBatch? spriteBatch;
    private RenderTarget2D? framebuffer;
    private MonoGameSoundCommandSink? soundSink;
    private SoundCommandSession? soundSession;
    private readonly TitleMusicData? titleMusicData;
    private readonly SoundCard soundCard;
    private MonoGameTitleMusic? titleMusic;
    private readonly CampSession? loadedCamp;
    private readonly string? saveDirectory;
    private readonly bool developerUnlocked;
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
        bool skipSaveRuleBookCheck = false)
    {
        this.developerUnlocked = developerUnlocked;
        this.titleMusicData = titleMusicData;
        this.soundCard = soundCard;
        this.gameFont = gameFont?.ToArray();
        titleSequence = new(titlePictures);
        this.explorationStart = explorationStart;
        this.demoExplorationStart = demoExplorationStart;
        this.loadedCamp = loadedCamp;
        this.saveDirectory = saveDirectory;
        menu = new(
            demoExplorationStart is not null,
            borderSymbols,
            saveDirectory,
            explorationStart?.ItemCatalog,
            explorationStart?.CombatSprites);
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
            skipSaveRuleBookCheck: skipSaveRuleBookCheck);
        combat = new(borderSymbols)
        {
            PresentationSlowdown = combatPresentationSlowdown,
        };
        shop = new(borderSymbols);
        postCombat = new(
            borderSymbols,
            explorationStart?.PictureLoader ??
            demoExplorationStart?.PictureLoader);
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
        graphics = new GraphicsDeviceManager(this);
        Content.RootDirectory = "Content";
        IsMouseVisible = true;
        Window.Title = "Champions of Krynn";
        graphics.PreferredBackBufferWidth =
            MonoGameTextScreen.Width * 2;
        graphics.PreferredBackBufferHeight =
            MonoGameTextScreen.Height * 2;
    }

    public MonoGameTextScreen Screen => screen;

    protected override void Initialize()
    {
        Window.AllowUserResizing = true;
        Window.TextInput += OnTextInput;
        base.Initialize();
    }

    protected override void LoadContent()
    {
        spriteBatch = new SpriteBatch(GraphicsDevice);
        framebuffer = new RenderTarget2D(
            GraphicsDevice,
            MonoGameTextScreen.Width,
            MonoGameTextScreen.Height);
        screen.Initialize(GraphicsDevice, gameFont);
        // Unimplemented: gameinit.pas:209-210, ClearBottomLine and
        // 'Loading...Please Wait' on row 24 while InitializeGame loads
        // the 8x8 sets and combat icons. The port loads before the first
        // frame is drawn.
        menu.Initialize(GraphicsDevice);
        titleSequence.Initialize(GraphicsDevice);
        exploration.Initialize(GraphicsDevice);
        combat.Initialize(GraphicsDevice);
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
        displayInput.Update(keyboard.GetPressedKeys());
        if (displayInput.IsPressed(Keys.F10))
        {
            displayOptions.ToggleIntegerScaling();
        }
        if (displayInput.IsPressed(Keys.F11))
        {
            displayOptions.ToggleFullscreen();
            graphics.IsFullScreen =
                displayOptions.Fullscreen;
            graphics.ApplyChanges();
        }
        if (displayInput.IsPressed(Keys.F12))
        {
            SaveScreenshot();
        }
        if (displayInput.IsPressed(Keys.F9))
        {
            displayOptions.ToggleHighContrast();
            screen.HighContrast =
                displayOptions.HighContrast;
        }
        if (displayInput.IsPressed(Keys.F8) &&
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
            (displayInput.IsPressed(Keys.Escape) ||
             displayInput.IsPressed(Keys.Q)))
        {
            // PORT DEFECT: in the source the demo reads no keys
            // (gameio.pas:149-150) and ends only with its script. The
            // port lets Escape or Q leave it from any demo screen, on the
            // user's instruction (2026-12-20).
            combat.Reset();
            exploration.Reset();
            menu.ReturnFromDemo(keyboard);
            titleSequence.Restart(keyboard);
            return;
        }
        if (!titleSequence.Complete)
        {
            titleSequence.Update(gameTime, keyboard);
            if (titleSequence.Complete)
            {
                menu.Reset(keyboard);
            }
        }
        else if (combat.Started)
        {
            combat.Update(gameTime, keyboard);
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
                        titleSequence.Restart(keyboard);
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
                    exploration.CombatGameDelay);
                combat.Reset();
            }
            return;
        }
        else if (shop.Started)
        {
            shop.Update(gameTime, keyboard);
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
            postCombat.Update(gameTime, keyboard);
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
                    titleSequence.Restart(keyboard);
                }
                else
                {
                    menu.ReturnAfterPartyDefeat(keyboard);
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
                    var message = camp.MapCommandEndMessage;
                    var redraw = camp.MapCommandRedraw;
                    camp.Reset();
                    exploration.ReturnToMapMenu(message, redraw, keyboard);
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
                    exploration.CombatGameDelay);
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
                combat.Start(
                    exploration.CombatParty,
                    exploration.CombatEncounter,
                    exploration.CreatureCatalog ??
                        throw new InvalidOperationException(
                            "Combat requires an injected creature catalog."),
                    exploration.CombatMapState,
                    exploration.ItemCatalog,
                    keyboard,
                    menu.IsDemo,
                    exploration.CombatGameDelay,
                    exploration.CombatMorale,
                    exploration.CombatMovementModifier,
                    exploration.CombatOverland,
                    exploration.CombatOverlandFacing,
                    exploration.TopJunctions,
                    exploration.Clock,
                    exploration.AdvanceTopJunctions,
                    developerUnlocked,
                    exploration.CombatAntiMagic);
                combat.SetTiles(
                    exploration.DungeonCombatTiles,
                    exploration.WildernessCombatTiles,
                    exploration.RandomCombatTiles);
                combat.SetSprites(
                    exploration.CombatSprites);
                return;
            }
            exploration.Update(gameTime, keyboard);
            if (exploration.ExitRequested ||
                (menu.IsDemo && exploration.SceneCompleted))
            {
                if (menu.IsDemo)
                {
                    exploration.Reset();
                    menu.ReturnFromDemo(keyboard);
                    titleSequence.Restart(keyboard);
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
            camp.Update(gameTime, keyboard);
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
            var mouse = Mouse.GetState();
            var (displayX, displayY, displayWidth, displayHeight) =
                displayOptions.IntegerScaling
                    ? displayLayout.Fit(
                        MonoGameTextScreen.Width,
                        MonoGameTextScreen.Height,
                        GraphicsDevice.Viewport.Width,
                        GraphicsDevice.Viewport.Height)
                    : (
                        0,
                        0,
                        GraphicsDevice.Viewport.Width,
                        GraphicsDevice.Viewport.Height);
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
        menu.OnTextInput(sender, args);
        exploration.OnTextInput(sender, args);
        camp.OnTextInput(sender, args);
        shop.OnTextInput(sender, args);
        postCombat.OnTextInput(sender, args);
        combat.OnTextInput(sender, args);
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
        if (displayInput.IsPressed(MonoGameDeveloperConsole.ToggleKey))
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

    protected override void Draw(GameTime gameTime)
    {
        if (spriteBatch is null || framebuffer is null)
        {
            return;
        }

        GraphicsDevice.SetRenderTarget(framebuffer);
        GraphicsDevice.Clear(Color.Black);
        spriteBatch.Begin(
            samplerState: SamplerState.PointClamp);
        try
        {
            if (titleSequence.Complete && combat.Started)
            {
                combat.Draw(spriteBatch, screen);
            }
            else if (titleSequence.Complete && shop.Started)
            {
                shop.Draw(
                    spriteBatch,
                    screen,
                    batch => exploration.DrawShopBackdrop(batch, screen));
            }
            else if (titleSequence.Complete && postCombat.Started)
            {
                postCombat.Draw(spriteBatch, screen);
            }
            else if (titleSequence.Complete && menu.CampActive)
            {
                camp.Draw(spriteBatch, screen);
            }
            else if (titleSequence.Complete &&
                     menu.AdventureRequested &&
                     camp.MapCommandActive)
            {
                camp.Draw(spriteBatch, screen);
            }
            else if (titleSequence.Complete && menu.AdventureRequested)
            {
                exploration.Draw(spriteBatch, screen);
                if (combatStartPause.Active &&
                    exploration.CombatRequested)
                {
                    // PORT DEFECT: user override. combatst.pas, lines
                    // 829-831, pauses on a clear row 24 and then prints the
                    // line, which DOS shows while it loads the battle; the
                    // port shows it for the pause.
                    BottomLine.Clear(screen);
                    screen.Write(
                        0,
                        BottomLine.Row,
                        CombatOpeningLine.Color,
                        0,
                        CombatOpeningLine.Text);
                }
            }
            else if (titleSequence.Complete)
            {
                menu.Draw(spriteBatch, screen);
            }
            else
            {
                titleSequence.Draw(spriteBatch, screen);
                if (titleSequence.CreditsVisible)
                {
                    menu.DrawCreditsFrame(
                        spriteBatch,
                        screen);
                }
            }
        }
        catch (Exception exception) when (
            menu.IsDemo &&
            IsRecoverableDemoFailure(exception))
        {
            combat.Reset();
            exploration.Reset();
            menu.RecoverFromDemo(Keyboard.GetState(), exception);
            menu.Draw(spriteBatch, screen);
        }
        try
        {
            screen.Draw(spriteBatch);
            developerConsole?.Draw(spriteBatch, screen);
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
            screen.Clear();
            menu.Draw(spriteBatch, screen);
            screen.Draw(spriteBatch);
        }
        spriteBatch.End();

        GraphicsDevice.SetRenderTarget(null);
        GraphicsDevice.Clear(Color.Black);
        spriteBatch.Begin(
            samplerState: SamplerState.PointClamp);
        var (x, y, width, height) =
            displayOptions.IntegerScaling
                ? displayLayout.Fit(
                    MonoGameTextScreen.Width,
                    MonoGameTextScreen.Height,
                    GraphicsDevice.Viewport.Width,
                    GraphicsDevice.Viewport.Height)
                : (
                    0,
                    0,
                    GraphicsDevice.Viewport.Width,
                    GraphicsDevice.Viewport.Height);
        spriteBatch.Draw(
            framebuffer,
            new Rectangle(x, y, width, height),
            Color.White);
        spriteBatch.End();
        base.Draw(gameTime);
    }

    private void SaveScreenshot()
    {
        if (framebuffer is null)
        {
            return;
        }
        var directory =
            Path.Combine(
                Environment.CurrentDirectory,
                "screenshots");
        Directory.CreateDirectory(directory);
        var path = Path.Combine(
            directory,
            $"champions-of-krynn-{DateTime.UtcNow:yyyyMMdd-HHmmss-fff}.png");
        try
        {
            using var stream = new FileStream(
                path,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None);
            framebuffer.SaveAsPng(
                stream,
                framebuffer.Width,
                framebuffer.Height);
            Console.WriteLine(
                $"Saved screenshot to {path}.");
        }
        catch (Exception exception) when (
            exception is IOException or
                UnauthorizedAccessException)
        {
            Console.Error.WriteLine(
                $"Could not save screenshot: {exception.Message}");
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
        titleSequence.Dispose();
        exploration.Dispose();
        screen.Dispose();
        combat.Dispose();
        menu.Dispose();
        camp.Dispose();
        shop.Dispose();
        postCombat.Dispose();
        framebuffer?.Dispose();
        spriteBatch?.Dispose();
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
                    effectsMode));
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
