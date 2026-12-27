using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Game;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Formats.Characters;
using ChampionsOfKrynn.Formats.Presentation;
using ChampionsOfKrynn.Presentation.MainMenu;
using ChampionsOfKrynn.Presentation.Characters;
using ChampionsOfKrynn.Presentation.Frames;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using ModernGoldBox.Core;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Presentation;
using ModernGoldBox.Presentation.Menus;

namespace ChampionsOfKrynn.MonoGame;

public sealed class MonoGameMainMenu
{
    private const byte MenuColor = 10;
    private const string PlayDemoQuery =
        "Champions of Krynn v1.2";

    private readonly StartupMenuSession session;
    private readonly bool demoAvailable;
    private readonly MonoGameFrameRenderer frameRenderer;
    // The Play / Demo prompt is the shared menu (ModernGoldBox.Presentation.Menus), drawn into the canvas the host shows over row 24.
    private readonly IndexedCanvas menuCanvas;
    private readonly CanvasText? menuText;
    private HorizontalMenuView? playDemoMenu;
    private readonly ChampionsIconArt iconArt;
    private readonly ChampionsFrames screenFrames;
    private readonly CharacterViewCanvas viewCanvas;
    private readonly ScreenPointerMapper pointerMapper = new();
    private readonly GamePointer gamePointer;
    private readonly InputEdgeTracker<bool> pointer = new();
    private readonly InputEdgeTracker<Keys> input = new();
    private readonly MonoGameStatusToast menuToast = new();
    private readonly MonoGameCombatSpriteResources? spriteResources;
    private readonly BaseItemCatalog? baseItems;
    private GraphicsDevice? graphics;
    private bool playDemoVisible;
    private bool preservePromptTimeout;

    public MonoGameMainMenu(
        GamePointer gamePointer,
        bool demoAvailable = false,
        DaxPicture? borderSymbols = null,
        string? saveDirectory = null,
        BaseItemCatalog? baseItems = null,
        MonoGameCombatSpriteResources? spriteResources = null,
        IndexedCanvas? menuCanvas = null,
        CanvasText? menuText = null)
    {
        this.menuCanvas = menuCanvas ?? new IndexedCanvas(MonoGameTextScreen.Width, MonoGameTextScreen.Height);
        this.menuText = menuText;
        iconArt = new ChampionsIconArt(spriteResources?.HeadLoader, spriteResources?.BodyLoader, spriteResources?.GenericLoader);
        screenFrames = new ChampionsFrames(borderSymbols);
        viewCanvas = new CharacterViewCanvas(
            this.menuCanvas,
            menuText,
            () => session!.CharacterView,
            () => !playDemoVisible && session!.Mode == StartupMenuMode.ViewCharacter,
            () => session!.ViewAnswered());
        this.demoAvailable = demoAvailable;
        frameRenderer = new(borderSymbols);
        this.spriteResources = spriteResources;
        this.baseItems = baseItems;
        this.gamePointer = gamePointer;
        session = CreateSession(saveDirectory, baseItems, gamePointer);
    }

    public void Initialize(GraphicsDevice graphicsDevice)
    {
        graphics = graphicsDevice ??
            throw new ArgumentNullException(nameof(graphicsDevice));
    }

    public void Dispose()
    {
        frameRenderer.Dispose();
    }

    public bool ExitRequested => session.ExitRequested;
    public bool IsDemo => session.IsDemo;
    public bool PlayDemoVisible => playDemoVisible;

    public bool AdventureRequested =>
        session.Mode == StartupMenuMode.Adventure &&
        session.GameLoop.Phase == GameLoopPhase.Exploration;

    public bool CampActive =>
        session.GameLoop.Phase == GameLoopPhase.Camp;

    public bool CombatActive =>
        session.GameLoop.Phase == GameLoopPhase.Combat;

    public bool PostCombatActive =>
        session.GameLoop.Phase == GameLoopPhase.PostCombat;

    public CampSession CampSession => session.Camp;

    public void LoadCamp(CampSession camp) =>
        session.LoadSession(camp);

    public void BeginLoadedAdventure() =>
        session.BeginLoadedAdventure();

    public void ReturnFromActiveAdventure(ushort trainingMask) =>
        session.ReturnFromActiveAdventure(trainingMask);

    public void Quit()
    {
        if (!session.ExitRequested)
        {
            session.GameLoop.Quit();
        }
    }

    public void EnterCamp()
    {
        if (session.GameLoop.Phase ==
            GameLoopPhase.Exploration)
        {
            session.GameLoop.EnterCamp();
        }
    }

    public void EnterCombat()
    {
        if (session.GameLoop.Phase ==
            GameLoopPhase.Exploration)
        {
            session.GameLoop.StartCombat();
        }
    }

    public void EnterPostCombat()
    {
        if (session.GameLoop.Phase ==
            GameLoopPhase.Combat)
        {
            session.GameLoop.EnterPostCombat();
        }
    }

    public void CompletePostCombat(
        CombatOutcome outcome,
        KeyboardState keyboard)
    {
        session.CompletePostCombat(outcome);
        if (outcome == CombatOutcome.PlayerDefeat)
        {
            ResetInput(keyboard);
        }
    }

    public void ReturnAfterPartyDefeat(KeyboardState keyboard)
    {
        session.ReturnAfterPartyDefeat();
        ResetInput(keyboard);
    }

    private void ResetInput(KeyboardState keyboard)
    {
        input.Reset(keyboard.GetPressedKeys());
        pointer.Reset(
            gamePointer.GetState().LeftButton == ButtonState.Pressed
                ? [true]
                : []);
    }

    public void LeaveCamp()
    {
        if (session.GameLoop.Phase ==
            GameLoopPhase.Camp)
        {
            session.GameLoop.EnterExploration();
        }
    }

    public void Reset(
        KeyboardState? keyboard = null)
    {
        if (preservePromptTimeout)
        {
            preservePromptTimeout = false;
        }
        else
        {
            OpenPlayDemo(false);
        }
        input.Reset(
            (keyboard ?? default).GetPressedKeys());
        pointer.Reset([]);
    }

    public void Update(
        GameTime gameTime,
        KeyboardState keyboard,
        MouseState mouse,
        int viewportX,
        int viewportY,
        int viewportWidth,
        int viewportHeight)
    {
        input.Update(keyboard.GetPressedKeys());
        pointer.Update(
            mouse.LeftButton == ButtonState.Pressed
                ? [true]
                : []);
        viewCanvas.TrackPointer(mouse);
        UpdateMenuToast(gameTime.ElapsedGameTime.TotalSeconds);
        if (playDemoVisible)
        {
            UpdatePlayDemo(gameTime, keyboard, mouse, viewportX, viewportY, viewportWidth, viewportHeight);
            return;
        }
        if (viewCanvas.Sync())
        {
            viewCanvas.Update(
                input.IsPressed, mouse, (viewportX, viewportY, viewportWidth, viewportHeight), gameTime.ElapsedGameTime.TotalSeconds);
            return;
        }
        if (SyncPartyScreen())
        {
            UpdatePartyScreen(gameTime, mouse, viewportX, viewportY, viewportWidth, viewportHeight);
        }
    }

    public void SuppressHeldInput(KeyboardState keyboard)
    {
        input.Reset(keyboard.GetPressedKeys());
    }

    public void OnTextInput(
        object? sender,
        TextInputEventArgs args) =>
        // The shared screens read menu keys themselves; only typed lines come from here.
        session.PartyScreen?.Type(args.Character);

    public void Draw(
        SpriteBatch spriteBatch,
        MonoGameTextScreen screen,
        bool clear = true)
    {
        if (clear)
        {
            screen.Clear();
        }
        if (!playDemoVisible &&
            session.Mode != StartupMenuMode.ViewCharacter)
        {
            DrawWindowFrame(
                spriteBatch,
                screen);
        }
        if (playDemoVisible)
        {
            // The shared Play / Demo menu is in the canvas; the host shows row 24 of it (KrynnGame.DrawFrame).
            return;
        }

        if (session.Mode == StartupMenuMode.ViewCharacter &&
            session.CharacterView is { } view)
        {
            if (viewCanvas.Sync())
            {
                DrawCharacterView(spriteBatch, screen, view, frameRenderer, session.TopJunctions);
            }
        }
        else if (session.Mode == StartupMenuMode.Adventure)
        {
            screen.Write(2, 3, 11, 0, "EXPLORATION");
            screen.Write(
                2,
                6,
                7,
                0,
                "ENTERING EXPLORATION");
        }
        // The party menu and the screens it opens are in the canvas, over the frame drawn above.
        DrawMenuToast(screen);
    }

    public void DrawCreditsFrame(
        SpriteBatch spriteBatch,
        MonoGameTextScreen screen) =>
        frameRenderer.DrawCreditsFrame(
            spriteBatch,
            screen);

    private void TryBeginDemo()
    {
        if (!demoAvailable)
        {
            return;
        }
        playDemoVisible = false;
        session.BeginDemo();
    }

    public void ReturnFromDemo(
        KeyboardState keyboard)
    {
        session.ReturnFromDemo();
        OpenPlayDemo(true);
        preservePromptTimeout = true;
        input.Reset(keyboard.GetPressedKeys());
        pointer.Reset([]);
    }

    public void RecoverFromDemo(
        KeyboardState keyboard,
        Exception exception)
    {
        session.ReturnFromDemo(
            $"DEMO STOPPED: {exception.Message}");
        OpenPlayDemo(true);
        input.Reset(keyboard.GetPressedKeys());
        pointer.Reset([]);
    }

    /// <summary>
    /// The parts of the frame (pixels: x, y, width, height) that shared menus draw in the canvas; the host shows them over the text grid.
    /// </summary>
    public IReadOnlyList<(int X, int Y, int Width, int Height, bool Transparent)> SharedMenuRegions
    {
        get
        {
            var cell = CanvasText.CellSize;
            if (viewCanvas.Regions() is { Count: > 0 } viewRegions)
            {
                return viewRegions;
            }
            if (playDemoVisible)
            {
                return playDemoMenu is null ? [] : [(0, 24 * cell, menuCanvas.Width, cell, false)];
            }
            if (menuText is null || session.PartyScreen is not { } partyScreen)
            {
                return [];
            }
            if (partyScreen.CoversScreen)
            {
                return [(0, 0, menuCanvas.Width, menuCanvas.Height, false)];
            }
            var inside = (cell, cell, 38 * cell, 22 * cell, true);
            // A passing notice shows on row 24 of the text grid for a moment; the bottom line waits for it.
            return menuToast.IsShowing ? [inside] : [inside, (0, 24 * cell, menuCanvas.Width, cell, false)];
        }
    }

    private bool SyncPartyScreen()
    {
        if (menuText is null || session.PartyScreen is not { } screen)
        {
            return false;
        }
        screenFrames.Junctions = session.TopJunctions;
        screen.Open(menuText, menuCanvas, screenFrames, iconArt);
        // A screen with nothing to ask is over as it opens.
        return ReferenceEquals(session.PartyScreen, screen);
    }

    private void UpdatePartyScreen(
        GameTime gameTime,
        MouseState mouse,
        int viewportX,
        int viewportY,
        int viewportWidth,
        int viewportHeight)
    {
        var screen = session.PartyScreen!;
        if (pointer.IsPressed(true) &&
            pointerMapper.TryMap(mouse.X, mouse.Y, viewportX, viewportY, viewportWidth, viewportHeight, out var column, out var row))
        {
            screen.PressClick(column, row);
        }
        else if (screen.TakesText)
        {
            // Letters, digits and spaces arrive as typed text (OnTextInput).
            if (input.IsPressed(Keys.Back))
            {
                screen.PressKey('\b', false);
            }
            else if (input.IsPressed(Keys.Delete))
            {
                screen.PressKey((char)83, true);
            }
            else if (SharedMenuKeys.Of(input.IsPressed) is var (typed, extendedKey) && (extendedKey || typed is '\r' or (char)27))
            {
                screen.PressKey(typed, extendedKey);
            }
        }
        else if (SharedMenuKeys.Of(input.IsPressed) is var (key, extended))
        {
            screen.PressKey(key, extended);
        }
        screen.Advance(gameTime.ElapsedGameTime.TotalMilliseconds);
    }

    public bool PlayDemoMenuOpen => playDemoVisible && playDemoMenu is not null;

    /// <summary>The canvas the Play / Demo menu is drawn into.</summary>
    public IndexedCanvas MenuCanvas => menuCanvas;

    /// <summary>fixmain.pas:100-104 and 143-147: opens the menu again, with its timeout.</summary>
    // PORT DEFECT: without the original font (8X8D1.DAX) the shared menu has nothing to draw its words with; the prompt is skipped and
    // the game goes on as if Play had been chosen. A game run from its real content always has the font.
    private void OpenPlayDemo(bool afterDemo)
    {
        if (menuText is null)
        {
            playDemoMenu = null;
            playDemoVisible = false;
            return;
        }
        menuCanvas.Fill(0, 24 * CanvasText.CellSize, menuCanvas.Width, CanvasText.CellSize, 0);
        playDemoMenu = PlayDemoMenu.Open(menuCanvas, menuText, afterDemo);
        playDemoVisible = true;
    }

    private void UpdatePlayDemo(
        GameTime gameTime,
        KeyboardState keyboard,
        MouseState mouse,
        int viewportX,
        int viewportY,
        int viewportWidth,
        int viewportHeight)
    {
        if (playDemoMenu is not { IsOpen: true } view)
        {
            return;
        }
        byte? answer = null;
        if (pointer.IsPressed(true) &&
            pointerMapper.TryMap(mouse.X, mouse.Y, viewportX, viewportY, viewportWidth, viewportHeight, out var column, out var row))
        {
            // menucore.pas:571-621: a click arrives as Enter with the mouse flag.
            if (view.PressClick(menuCanvas, column, row, new MenuClickContext()) is { } click)
            {
                answer = click.Value;
            }
        }
        else if (MenuKeyOf(keyboard) is { } key)
        {
            answer = view.PressKey(menuCanvas, key.Character, key.Extended);
        }
        else
        {
            answer = view.Advance(gameTime.ElapsedGameTime.TotalMilliseconds);
        }
        if (answer is not { } chosen)
        {
            return;
        }
        if (PlayDemoMenu.ChoseDemo(chosen, view.Menu.ExtendedKey))
        {
            if (demoAvailable)
            {
                TryBeginDemo();
            }
            else
            {
                OpenPlayDemo(false);
            }
            return;
        }
        // Any other answer, Play or an extended key such as Escape, goes on to the game (fixmain.pas:105 tests for 'D' only).
        playDemoVisible = false;
    }

    /// <summary>The key MenuHorizontal would read for the keys that went down this frame, or null for none.</summary>
    private (char Character, bool Extended)? MenuKeyOf(KeyboardState keyboard)
    {
        if (Pressed(keyboard, Keys.Left)) return ((char)75, true);
        if (Pressed(keyboard, Keys.Right)) return ((char)77, true);
        if (Pressed(keyboard, Keys.Up)) return ((char)72, true);
        if (Pressed(keyboard, Keys.Down)) return ((char)80, true);
        if (Pressed(keyboard, Keys.PageUp)) return ((char)73, true);
        if (Pressed(keyboard, Keys.PageDown)) return ((char)81, true);
        if (Pressed(keyboard, Keys.Home)) return ((char)71, true);
        if (Pressed(keyboard, Keys.End)) return ((char)79, true);
        if (Pressed(keyboard, Keys.Escape)) return ((char)27, false);
        if (Pressed(keyboard, Keys.Enter)) return ((char)13, false);
        if (Pressed(keyboard, Keys.Space)) return (' ', false);
        for (var letter = Keys.A; letter <= Keys.Z; letter++)
        {
            if (Pressed(keyboard, letter)) return ((char)('A' + (letter - Keys.A)), false);
        }
        for (var digit = 0; digit <= 9; digit++)
        {
            if (Pressed(keyboard, Keys.D0 + digit) || Pressed(keyboard, Keys.NumPad0 + digit)) return ((char)('0' + digit), false);
        }
        return null;
    }

    internal static void DrawCharacterView(
        SpriteBatch spriteBatch,
        MonoGameTextScreen screen,
        CharacterViewSession view,
        MonoGameFrameRenderer frameRenderer,
        (int First, int Second, int Third) topJunctions)
    {
        var (first, second, third) = topJunctions;
        switch (view.Layer)
        {
            case CharacterViewLayer.Sheet:
                frameRenderer.DrawCharacterSheetFrame(spriteBatch, screen, first, second, third);
                break;
            case CharacterViewLayer.Party:
                frameRenderer.DrawWindowFrame(spriteBatch, screen, junction0: first, junction1: second, junction2: third);
                break;
            default:
                frameRenderer.DrawTitleInset(spriteBatch, screen, first, second, third);
                break;
        }
    }

    private void UpdateMenuToast(double elapsedSeconds) =>
        menuToast.Update(ActiveMenuToast(), elapsedSeconds);

    private string ActiveMenuToast()
    {
        var status = session.Mode == StartupMenuMode.ViewCharacter ? string.Empty : session.Status;
        if (status.StartsWith(
                "UP/DOWN SELECT",
                StringComparison.Ordinal) ||
            status.StartsWith(
                "LEFT/RIGHT ADJUST",
                StringComparison.Ordinal))
        {
            return string.Empty;
        }
        return status;
    }

    private void DrawMenuToast(MonoGameTextScreen screen) =>
        menuToast.Draw(screen, MenuColor);

    private bool Pressed(
        KeyboardState _,
        Keys key) =>
        input.IsPressed(key);

    private void DrawWindowFrame(
        SpriteBatch spriteBatch,
        MonoGameTextScreen screen) =>
        frameRenderer.DrawWindowFrame(
            spriteBatch,
            screen,
            junction0: session.TopJunctions.First,
            junction1: session.TopJunctions.Second,
            junction2: session.TopJunctions.Third);

    private static StartupMenuSession CreateSession(
        string? saveDirectory,
        BaseItemCatalog? baseItems,
        GamePointer gamePointer)
    {
        var directory =
            MonoGamePresentationHelpers.ResolveSaveDirectory(
                saveDirectory);
        var creationSaves = new CreatedCharacterSaveService(directory);
        var partySaves = new PartySaveService(directory);
        var partyReader = new PartySaveReader(
            new LoadedCharacterRecalculation(baseItems));
        var characterReader = new CharacterSaveReader();
        // saveload.pas:LoadChar, line 511: RecalcStats, the equipment
        // part of which needs the item catalog.
        var savedCharacters = new SavedCharacterAdditionService(
            characterReader,
            new CharacterDerivedStatCalculator(),
            baseItems is null ? null : () => baseItems);
        return new(
            new SystemRandom(),
            new(
                creationSaves.Save,
                creationSaves.Delete,
                () => savedCharacters.DiscoverSavedCharacters(
                    directory),
                (party, stem) => savedCharacters.AddToParty(
                    party,
                    directory,
                    stem),
                partySaves.Save,
                () => partyReader.Discover(directory),
                slot => partyReader.Read(directory, slot),
                stem => characterReader.Read(
                    directory,
                    stem,
                    new(1),
                    index => new(index + 1))
                    .Identity.Name,
                MouseOn: () => gamePointer.On,
                SwitchMouse: gamePointer.Switch),
            baseItems);
    }
}
