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
    private const byte QueryColor = 13;
    private const byte MenuColor = 10;
    private const byte HighlightColor = 15;
    private const string PlayDemoQuery =
        "Champions of Krynn v1.2";

    private readonly StartupMenuSession session;
    private readonly bool demoAvailable;
    private readonly MonoGameFrameRenderer frameRenderer;
    // The Play / Demo prompt is the shared menu (ModernGoldBox.Presentation.Menus), drawn into the canvas the host shows over row 24.
    private readonly IndexedCanvas menuCanvas;
    private readonly CanvasText? menuText;
    private HorizontalMenuView? playDemoMenu;
    // The party menu's list of functions is the shared vertical menu too (see MainMenuList). Without the original font it cannot be
    // drawn, and the earlier text-grid list below still serves.
    private PartyPickMenu? pickMenu;
    private bool pickShown;
    private YesNoPrompt? yesNoPrompt;
    private bool yesNoShown;
    private PartyRosterPanel? rosterPanel;
    private CharacterSheetPanel? sheetPanel;
    private ViewCharacterMenu? viewMenu;
    private ItemListMenu? itemMenu;
    private CoinListMenu? coinMenu;
    private bool coinMenuShown;
    private string coinMenuSignature = string.Empty;
    private bool itemMenuShown;
    private string itemMenuSignature = string.Empty;
    private bool viewMenuShown;
    private WordsPrompt? wordsPrompt;
    private bool wordsShown;
    private StartupMenuList? mainList;
    private StartupListLayout? mainListLayout;
    private bool mainListShown;
    private string mainListSignature = string.Empty;
    private readonly ScreenPointerMapper pointerMapper = new();
    private readonly InputEdgeTracker<bool> pointer = new();
    private readonly InputEdgeTracker<Keys> input = new();
    private readonly TextRevealState itemConfirmationText =
        new(60);
    private readonly MonoGameStatusToast menuToast = new();
    private readonly MonoGameCombatSpriteResources? spriteResources;
    private readonly BaseItemCatalog? baseItems;
    private readonly MonoGameCharacterAppearanceRenderer appearanceRenderer;
    private GraphicsDevice? graphics;
    private bool playDemoVisible;
    private bool preservePromptTimeout;

    public MonoGameMainMenu(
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
        this.demoAvailable = demoAvailable;
        frameRenderer = new(borderSymbols);
        this.spriteResources = spriteResources;
        appearanceRenderer = new(spriteResources);
        this.baseItems = baseItems;
        session = CreateSession(saveDirectory, baseItems);
    }

    public void Initialize(GraphicsDevice graphicsDevice)
    {
        graphics = graphicsDevice ??
            throw new ArgumentNullException(nameof(graphicsDevice));
    }

    public void Dispose()
    {
        frameRenderer.Dispose();
        appearanceRenderer.Dispose();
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
            WindowPointer.GetState().LeftButton == ButtonState.Pressed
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
        UpdateMenuToast(gameTime.ElapsedGameTime.TotalSeconds);
        ForgetStaleSharedMenus();
        if (session.RunPendingWork())
        {
            // saveload.pas:656-657 and 791-792: the Loading or Saving
            // notice has been drawn for a frame; the read or write ran
            // now, with no key read on this frame.
            return;
        }
        if (playDemoVisible)
        {
            UpdatePlayDemo(gameTime, keyboard, mouse, viewportX, viewportY, viewportWidth, viewportHeight);
            return;
        }

        if (session.CharacterView is { } characterView &&
            characterView.Mode ==
                CharacterViewMode.Confirmation &&
            characterView.SelectedItem is not null)
        {
            itemConfirmationText.SetText(
                characterView.ConfirmationMessage);
            itemConfirmationText.Advance(
                gameTime.ElapsedGameTime.TotalSeconds);
            if (!itemConfirmationText.Complete)
            {
                return;
            }
        }
        else
        {
            itemConfirmationText.SetText(string.Empty);
        }

        if (SyncMainList())
        {
            UpdateMainList(keyboard, mouse, viewportX, viewportY, viewportWidth, viewportHeight);
            return;
        }
        if (SyncCoinMenu())
        {
            UpdateCoinMenu(keyboard, mouse, viewportX, viewportY, viewportWidth, viewportHeight);
            return;
        }
        if (SyncItemMenu())
        {
            UpdateItemMenu(keyboard, mouse, viewportX, viewportY, viewportWidth, viewportHeight);
            return;
        }
        if (SyncViewMenu())
        {
            UpdateViewMenu(keyboard, mouse, viewportX, viewportY, viewportWidth, viewportHeight);
            return;
        }
        if (SyncWords())
        {
            UpdateWords(keyboard, mouse, viewportX, viewportY, viewportWidth, viewportHeight);
            return;
        }
        if (SyncYesNo())
        {
            UpdateYesNo(keyboard, mouse, viewportX, viewportY, viewportWidth, viewportHeight);
            return;
        }
        if (SyncPartyPick())
        {
            UpdatePartyPick(keyboard, mouse, viewportX, viewportY, viewportWidth, viewportHeight);
            return;
        }

        if (session.CharacterCreation is { } creation)
        {
            if (Pressed(keyboard, Keys.Escape))
            {
                session.Cancel();
            }
            else if (creation.Step == CharacterCreationStep.Name)
            {
                if (Pressed(keyboard, Keys.Back))
                {
                    creation.Backspace();
                }
                if (Pressed(keyboard, Keys.Enter))
                {
                    session.SubmitCharacterCreation();
                }
            }
            else
            {
                if (Pressed(keyboard, Keys.Left))
                {
                    if (creation.Step <=
                        CharacterCreationStep.Alignment)
                    {
                        creation.MoveActionSelection(-1);
                    }
                    else
                    {
                        creation.MoveSelection(-1);
                    }
                }
                if (Pressed(keyboard, Keys.Right))
                {
                    if (creation.Step <=
                        CharacterCreationStep.Alignment)
                    {
                        creation.MoveActionSelection(1);
                    }
                    else
                    {
                        creation.MoveSelection(1);
                    }
                }
                if (Pressed(keyboard, Keys.Up))
                {
                    creation.MoveSelection(-1);
                }
                if (Pressed(keyboard, Keys.Down))
                {
                    creation.MoveSelection(1);
                }
                if (Pressed(keyboard, Keys.Enter) ||
                    Pressed(keyboard, Keys.Space))
                {
                    session.SubmitCharacterCreation();
                }
            }
        }
        else
        {
            if (session.Mode is StartupMenuMode.EnterModifiedName or
                StartupMenuMode.EnterCharacterSaveName)
            {
                if (Pressed(keyboard, Keys.Back))
                {
                    session.Backspace();
                }
                if (Pressed(keyboard, Keys.Enter))
                {
                    session.Activate();
                }
            }
            else
            {
                if (session.Mode == StartupMenuMode.ModifyCharacter &&
                    session.Selection == 6 &&
                    Pressed(keyboard, Keys.Back))
                {
                    session.Backspace();
                }
                if (session.Mode == StartupMenuMode.ViewCharacter &&
                    session.CharacterView?.AcceptsTextInput == true &&
                    Pressed(keyboard, Keys.Back))
                {
                    session.Backspace();
                }
                if (Pressed(keyboard, Keys.Up))
                {
                    session.MoveSelection(-1);
                }
                if (Pressed(keyboard, Keys.Down))
                {
                    session.MoveSelection(1);
                }
                if (session.Mode == StartupMenuMode.ViewCharacter)
                {
                    if (Pressed(keyboard, Keys.Left))
                    {
                        session.CharacterView?.MoveHorizontal(-1);
                    }
                    if (Pressed(keyboard, Keys.Right))
                    {
                        session.CharacterView?.MoveHorizontal(1);
                    }
                }
                if (session.Mode is
                    StartupMenuMode.ChoosePartySave or
                    StartupMenuMode.ChoosePartySaveSlot)
                {
                    if (Pressed(keyboard, Keys.Left))
                    {
                        session.MoveSelection(-1);
                    }
                    if (Pressed(keyboard, Keys.Right))
                    {
                        session.MoveSelection(1);
                    }
                }
                if (session.Mode ==
                    StartupMenuMode.ChooseLevelUpSpell)
                {
                    if (Pressed(keyboard, Keys.Left))
                    {
                        session.MoveLevelUpSpellCommand(-1);
                    }
                    if (Pressed(keyboard, Keys.Right))
                    {
                        session.MoveLevelUpSpellCommand(1);
                    }
                    if (Pressed(keyboard, Keys.PageUp))
                    {
                        session.HandleLevelUpSpellKey(
                            MenuKey.Scan(MenuScanCode.PageUp));
                    }
                    if (Pressed(keyboard, Keys.PageDown))
                    {
                        session.HandleLevelUpSpellKey(
                            MenuKey.Scan(MenuScanCode.PageDown));
                    }
                }
                if (session.Mode ==
                    StartupMenuMode.ChooseSavedCharacter)
                {
                    if (Pressed(keyboard, Keys.Left))
                    {
                        session.MoveSavedCharacterAction(-1);
                    }
                    if (Pressed(keyboard, Keys.Right))
                    {
                        session.MoveSavedCharacterAction(1);
                    }
                }
                if (session.Mode == StartupMenuMode.ChoosePartyMember)
                {
                    if (Pressed(keyboard, Keys.Left))
                    {
                        session.MovePartyPickAction(-1);
                    }
                    if (Pressed(keyboard, Keys.Right))
                    {
                        session.MovePartyPickAction(1);
                    }
                }
                if (session.Mode is
                    StartupMenuMode.ConfirmDrop or
                    StartupMenuMode.ConfirmExit or
                    StartupMenuMode.ConfirmCharacterSaveOverwrite or
                    StartupMenuMode.ConfirmPartySaveOverwrite or
                    StartupMenuMode.ConfirmTraining or
                    StartupMenuMode.ConfirmKnightPromotion)
                {
                    if (Pressed(keyboard, Keys.Left))
                    {
                        session.MoveSelection(-1);
                    }
                    if (Pressed(keyboard, Keys.Right))
                    {
                        session.MoveSelection(1);
                    }
                }
                if (session.Mode == StartupMenuMode.ModifyCharacter)
                {
                    if (Pressed(keyboard, Keys.Left))
                    {
                        if (session.Selection == 6)
                        {
                            session.AdjustModification(false);
                        }
                        else
                        {
                            session.MoveModificationAction(-1);
                        }
                    }
                    if (Pressed(keyboard, Keys.Right))
                    {
                        if (session.Selection == 6)
                        {
                            session.AdjustModification(true);
                        }
                        else
                        {
                            session.MoveModificationAction(1);
                        }
                    }
                }
                // Space ends a MenuHorizontal with ' ' (menucore.pas:398-400),
                // which the spell menu's loop ignores (magic.pas:519-521).
                if (Pressed(keyboard, Keys.Enter) ||
                    Pressed(keyboard, Keys.Space) &&
                    session.Mode !=
                        StartupMenuMode.ChooseLevelUpSpell &&
                    !(session.Mode ==
                      StartupMenuMode.ModifyCharacter &&
                      session.Selection == 6))
                {
                    session.Activate();
                }
            }

            if (session.Mode == StartupMenuMode.MainMenu &&
                Pressed(keyboard, Keys.F1))
            {
                session.BeginCharacterCreation();
            }
            if (Pressed(keyboard, Keys.Escape))
            {
                session.Cancel();
            }
        }

        var menuPointerColumn = 0;
        var menuPointerRow = 0;
        var menuPointerMapped = pointerMapper.TryMap(
            mouse.X,
            mouse.Y,
            viewportX,
            viewportY,
            viewportWidth,
            viewportHeight,
            out menuPointerColumn,
            out menuPointerRow);
        if (pointer.IsPressed(true) &&
            menuPointerMapped &&
            menuPointerColumn is >= 9 and <= 38 &&
            session.Mode == StartupMenuMode.MainMenu)
        {
            var optionIndex = menuPointerRow - 12;
            if (optionIndex >= 0 &&
                optionIndex < session.Options.Count)
            {
                session.MoveSelection(
                    optionIndex - session.Selection);
                session.Activate();
            }
        }

    }

    public void SuppressHeldInput(KeyboardState keyboard)
    {
        input.Reset(keyboard.GetPressedKeys());
    }

    public void OnTextInput(
        object? sender,
        TextInputEventArgs args)
    {
        session.Type(args.Character);
    }

    public void Draw(
        SpriteBatch spriteBatch,
        MonoGameTextScreen screen,
        bool clear = true)
    {
        DrawMenu(spriteBatch, screen, clear);
        MonoGamePresentationHelpers.DrawPleaseWait(
            screen,
            session.PleaseWait);
    }

    private void DrawMenu(
        SpriteBatch spriteBatch,
        MonoGameTextScreen screen,
        bool clear)
    {
        if (clear)
        {
            screen.Clear();
        }
        if (!playDemoVisible &&
            session.Mode is not (StartupMenuMode.ViewCharacter or
                StartupMenuMode.ChooseLevelUpSpell))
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

        if (session.CharacterCreation is { } creation)
        {
            DrawCharacterCreation(
                spriteBatch,
                screen,
                creation);
            return;
        }

        if (session.Mode is
            StartupMenuMode.MainMenu or
            StartupMenuMode.ChoosePartyMember or
            StartupMenuMode.ConfirmDrop or
            StartupMenuMode.ConfirmExit or
            StartupMenuMode.ConfirmCharacterSaveOverwrite or
            StartupMenuMode.EnterCharacterSaveName)
        {
            DrawMainMenu(screen);
        }
        else if (session.Mode == StartupMenuMode.ViewCharacter &&
                 session.CharacterView is { } view)
        {
            DrawCharacterView(spriteBatch, screen, view);
        }
        else if (session.Mode ==
                     StartupMenuMode.ChooseLevelUpSpell &&
                 session.LevelUpSpellMenu is { } levelUp)
        {
            // chargen.pas:1813 SpellMenu(4, 4, ...): idx < 0 draws the
            // title inset (viewchar.pas:1138-1143).
            frameRenderer.DrawTitleInset(
                spriteBatch,
                screen,
                session.TopJunctions.First,
                session.TopJunctions.Second,
                session.TopJunctions.Third);
            DrawSpellMenu(
                screen,
                levelUp.Character,
                LevelUpSpellMenuSession.Title,
                levelUp.Menu,
                levelUp.Commands,
                LevelUpSpellMenuSession.Query);
        }
        else if (session.Mode ==
                 StartupMenuMode.ChooseSavedCharacter)
        {
            DrawSavedCharacterMenu(
                spriteBatch,
                screen);
        }
        else if (session.Mode ==
                 StartupMenuMode.ModifyCharacter &&
                 session.SelectedCharacter is { } modified)
        {
            DrawModificationScreen(
                spriteBatch,
                screen,
                modified);
        }
        else if (session.Mode ==
                 StartupMenuMode.ConfirmTraining &&
                 session.SelectedCharacter is { } trainee)
        {
            DrawTrainingConfirmation(screen, trainee);
        }
        else if (session.Mode ==
                 StartupMenuMode.ConfirmKnightPromotion &&
                 session.SelectedCharacter is { } petitioner)
        {
            DrawKnightPromotion(screen, petitioner);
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
        else
        {
            DrawDialog(screen);
        }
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
            ForgetStaleSharedMenus();
            var regions = SharedMenuRegionsWithoutRoster;
            if (!RosterOnCanvas)
            {
                return regions;
            }
            var count = session.Party.Members.Count;
            return [(CanvasText.CellSize, 2 * CanvasText.CellSize, 38 * CanvasText.CellSize, (count + 3) * CanvasText.CellSize, false), .. regions];
        }
    }

    private IReadOnlyList<(int X, int Y, int Width, int Height, bool Transparent)> SharedMenuRegionsWithoutRoster
    {
        get
        {
            var cell = CanvasText.CellSize;
            if (itemMenuShown && itemMenu is { IsOpen: true } && ItemsOnCanvas)
            {
                var itemRegions = new List<(int X, int Y, int Width, int Height, bool Transparent)>
                {
                    (ItemListMenu.Left * cell, ItemListMenu.Top * cell, (ItemListMenu.Right - ItemListMenu.Left + 1) * cell,
                        (ItemListMenu.Bottom - ItemListMenu.Top + 1) * cell, false),
                };
                if (!menuToast.IsShowing)
                {
                    itemRegions.Add((0, 24 * cell, menuCanvas.Width, cell, false));
                }
                return itemRegions;
            }
            if (SheetOnCanvas)
            {
                // The sheet's texts over the frame the text grid draws (the canvas pixels of color 0 show it).
                var sheetRegion = (cell, cell, 38 * cell, 22 * cell, true);
                var bottomLine = (0, 24 * cell, menuCanvas.Width, cell, false);
                if (viewMenuShown && viewMenu is { IsOpen: true } && !menuToast.IsShowing)
                {
                    return [sheetRegion, bottomLine];
                }
                // The coin menu's bottom line, and the amount's question and digits (money.pas:InputNumberMax).
                var coins = session.CharacterView is { Mode: CharacterViewMode.MoneyTypes or CharacterViewMode.MoneyAmount };
                return coins && !menuToast.IsShowing ? [sheetRegion, bottomLine] : [sheetRegion];
            }
            if (playDemoVisible && playDemoMenu is not null)
            {
                return [(0, 24 * cell, menuCanvas.Width, cell, false)];
            }
            if (mainListShown && mainList is { IsOpen: true } && mainListLayout is { } layout)
            {
                var list = (layout.Left * cell, layout.Top * cell, (layout.Right - layout.Left + 1) * cell,
                    (layout.Bottom - layout.Top + 1) * cell, false);
                // A status notice (menuToast) shows on row 24 for a moment; the bottom line waits for it.
                // Row 23 is the window frame's bottom edge; a one-line menu is on row 24 only (menucore.pas:504-509 DKK; a two-line menu
                // would use row 23, which these lists never have).
                return menuToast.IsShowing ? [list] : [list, (0, 24 * cell, menuCanvas.Width, cell, false)];
            }
            if ((yesNoShown && yesNoPrompt is { IsOpen: true }) || (wordsShown && wordsPrompt is { IsOpen: true }))
            {
                return menuToast.IsShowing ? [] : [(0, 24 * cell, menuCanvas.Width, cell, false)];
            }
            if (pickShown && pickMenu is { IsOpen: true })
            {
                return menuToast.IsShowing ? [] : [(0, 24 * cell, menuCanvas.Width, cell, false)];
            }
            return [];
        }
    }

    /// <summary>
    /// Keeps the sheet's bottom line ("Items Spells Trade Drop Exit", viewchar.pas:ViewCharMenu) in step with the session: it is up while
    /// the party menu's View Character shows the sheet. False when it does not apply.
    /// </summary>
    private bool SyncViewMenu()
    {
        if (!SheetOnCanvas || session.CharacterView is not { Mode: CharacterViewMode.Sheet } view)
        {
            viewMenuShown = false;
            return false;
        }
        viewMenu ??= new ViewCharacterMenu(menuText!);
        var offer = view.SheetOffer;
        if (!viewMenuShown || !viewMenu.IsOpen || viewMenu.Offer != offer)
        {
            viewMenu.Open(menuCanvas, offer);
        }
        viewMenuShown = true;
        return true;
    }

    private void UpdateViewMenu(
        KeyboardState keyboard,
        MouseState mouse,
        int viewportX,
        int viewportY,
        int viewportWidth,
        int viewportHeight)
    {
        ViewCharacterWord? word = null;
        if (pointer.IsPressed(true) &&
            pointerMapper.TryMap(mouse.X, mouse.Y, viewportX, viewportY, viewportWidth, viewportHeight, out var column, out var row))
        {
            word = viewMenu!.PressClick(menuCanvas, column, row);
        }
        else if (MenuKeyOf(keyboard) is { } key)
        {
            word = viewMenu!.PressKey(menuCanvas, key.Character, key.Extended);
        }
        if (word is not { } chosen)
        {
            return;
        }
        var view = session.CharacterView!;
        var index = view.Options.ToList().IndexOf(chosen.ToString());
        if (index >= 0)
        {
            view.MoveSelection(index - view.Selection);
            session.Activate();
        }
    }

    /// <summary>The item list of the party menu's View Character is the shared vertical menu's (viewchar.pas:UseItemMenu), in the canvas.</summary>
    private bool ItemsOnCanvas =>
        menuText is not null && !playDemoVisible && session.CharacterCreation is null && session.Mode == StartupMenuMode.ViewCharacter &&
        session.CharacterView is { Mode: CharacterViewMode.Items } view && view.ItemRows.Count > 0;

    private static IReadOnlyList<string> ItemWords(CharacterViewSession view) =>
        view.ItemActionOptions.Where(word => word != "Exit").ToArray();

    private bool SyncItemMenu()
    {
        if (!ItemsOnCanvas)
        {
            itemMenuShown = false;
            return false;
        }
        var view = session.CharacterView!;
        itemMenu ??= new ItemListMenu(menuText!);
        var words = ItemWords(view);
        var signature = string.Join('|', view.ItemRows) + "\u0001" + string.Join('|', words);
        if (!itemMenuShown || !itemMenu.IsOpen || signature != itemMenuSignature)
        {
            var top = itemMenuShown ? itemMenu.PageTop : 0;
            itemMenuSignature = signature;
            itemMenu.Open(menuCanvas, view.ItemRows, words, top, view.ItemSelection);
        }
        itemMenuShown = true;
        return true;
    }

    private void UpdateItemMenu(
        KeyboardState keyboard,
        MouseState mouse,
        int viewportX,
        int viewportY,
        int viewportWidth,
        int viewportHeight)
    {
        VerticalMenuResult? result = null;
        if (pointer.IsPressed(true) &&
            pointerMapper.TryMap(mouse.X, mouse.Y, viewportX, viewportY, viewportWidth, viewportHeight, out var column, out var row))
        {
            result = itemMenu!.PressClick(menuCanvas, column, row);
        }
        else if (MenuKeyOf(keyboard) is { } key)
        {
            result = itemMenu!.PressKey(menuCanvas, key.Character, key.Extended);
        }
        if (result is null)
        {
            return;
        }
        if (result.Row is not { } picked)
        {
            session.Cancel();
            return;
        }
        var view = session.CharacterView!;
        view.MoveSelection(picked - view.Selection);
        view.MoveItemActionSelection(result.Key - view.ItemActionSelection);
        session.Activate();
    }

    private bool CoinsOnCanvas =>
        SheetOnCanvas && session.CharacterView is { Mode: CharacterViewMode.MoneyTypes };

    /// <summary>Keeps the coin list of Drop and Trade (viewchar.pas:DropMoneyMenu) in step with the session. False when it does not apply.</summary>
    private bool SyncCoinMenu()
    {
        if (!CoinsOnCanvas)
        {
            coinMenuShown = false;
            return false;
        }
        var view = session.CharacterView!;
        coinMenu ??= new CoinListMenu(menuText!);
        var signature = string.Join('|', view.MoneyRows);
        if (!coinMenuShown || !coinMenu.IsOpen || signature != coinMenuSignature)
        {
            coinMenuSignature = signature;
            coinMenu.Open(menuCanvas, view.MoneyRows, view.Selection);
        }
        coinMenuShown = true;
        return true;
    }

    private void UpdateCoinMenu(
        KeyboardState keyboard,
        MouseState mouse,
        int viewportX,
        int viewportY,
        int viewportWidth,
        int viewportHeight)
    {
        VerticalMenuResult? result = null;
        if (pointer.IsPressed(true) &&
            pointerMapper.TryMap(mouse.X, mouse.Y, viewportX, viewportY, viewportWidth, viewportHeight, out var column, out var row))
        {
            result = coinMenu!.PressClick(menuCanvas, column, row);
        }
        else if (MenuKeyOf(keyboard) is { } key)
        {
            result = coinMenu!.PressKey(menuCanvas, key.Character, key.Extended);
        }
        if (result is null)
        {
            return;
        }
        if (result.Row is not { } picked)
        {
            session.Cancel();
            return;
        }
        var view = session.CharacterView!;
        view.MoveSelection(picked - view.Selection);
        if (view.MoneyActionSelection != 0)
        {
            view.MoveMoneyActionSelection(-view.MoneyActionSelection);
        }
        session.Activate();
    }

    /// <summary>money.pas:InputNumberMax (CoK 216-262): the question in light green and the digits in white, on the bottom line.</summary>
    private void DrawAmountPromptOnCanvas(CharacterViewSession view)
    {
        CanvasText.ClearRect(menuCanvas, 0, 24, 39, 24);
        var prompt = view.MoneyAmountPrompt;
        menuText!.DisplayString(menuCanvas, 0, 24, 10, 0, prompt);
        menuText.DisplayString(menuCanvas, prompt.Length, 24, 15, 0, view.TextInput);
    }

    /// <summary>The sheet of View Character in the party menu is the shared panel's (viewchar.pas:DisplayChar), drawn in the canvas.</summary>
    private bool SheetOnCanvas =>
        menuText is not null && !playDemoVisible && session.CharacterCreation is null && session.Mode == StartupMenuMode.ViewCharacter &&
        session.CharacterView is { Mode: CharacterViewMode.Sheet or CharacterViewMode.MoneyTypes or CharacterViewMode.MoneyAmount };

    private void DrawSheetOnCanvas(CharacterViewSession view)
    {
        sheetPanel ??= new CharacterSheetPanel(menuText!, new PartyRosterPanel(menuText!));
        // While the money menus draw in the money box, the box is theirs: it is neither cleared nor drawn again.
        var sheetMode = view.Mode == CharacterViewMode.Sheet;
        if (sheetMode)
        {
            CanvasText.ClearRect(menuCanvas, 1, 1, 38, 22);
        }
        var contents = CharacterSheetContentsBuilder.Build(view.Character, view.Sheet);
        sheetPanel.Draw(menuCanvas, contents, InterfaceState.MainMenu, drawMoney: sheetMode);
    }

    /// <summary>The party list of the party menu is the shared panel's (charhlp.pas:DisplayParty), drawn in the canvas.</summary>
    private bool RosterOnCanvas =>
        menuText is not null && !playDemoVisible && session.CharacterCreation is null && session.Party.Members.Count > 0 &&
        session.Mode is StartupMenuMode.MainMenu or StartupMenuMode.ChoosePartyMember or StartupMenuMode.ConfirmDrop or
            StartupMenuMode.ConfirmExit or StartupMenuMode.ConfirmCharacterSaveOverwrite or StartupMenuMode.EnterCharacterSaveName;

    private void DrawRosterOnCanvas()
    {
        MonoGamePresentationHelpers.RecalculatePartyEquipment(session.Party, baseItems);
        rosterPanel ??= new PartyRosterPanel(menuText!);
        // DisplayParty clears only the member rows; the header rows (2 and 3) are cleared by the frame redraw in the source and in DKK.
        // This canvas is not redrawn, so what the Add list left there is cleared here.
        CanvasText.ClearRect(menuCanvas, 1, 2, 38, 3);
        var members = session.Party.Members.Select(member => (IPartyMember)new PartyMemberView(member)).ToArray();
        var highlight = session.Party.Current is { } current ? session.Party.Members.ToList().IndexOf(current) : -1;
        rosterPanel.DisplayParty(menuCanvas, members, highlight, InterfaceState.MainMenu, false);
    }

    /// <summary>
    /// A shared menu stops showing the moment the session leaves its mode, not at the next update (a choice that returns to the party
    /// menu changes the mode inside an update, and an early return or a notice can keep the next sync away), so what the canvas still
    /// holds of it never shows over the screen that follows.
    /// </summary>
    private void ForgetStaleSharedMenus()
    {
        var expected = session.Mode switch
        {
            StartupMenuMode.MainMenu => StartupMenuList.MainMenu,
            StartupMenuMode.ChooseSavedCharacter => StartupMenuList.AddCharacter,
            _ => null,
        };
        if (mainListShown && (expected is null || !ReferenceEquals(expected, mainListLayout) || session.CharacterCreation is not null))
        {
            mainListShown = false;
        }
        if (coinMenuShown && !CoinsOnCanvas)
        {
            coinMenuShown = false;
        }
        if (itemMenuShown && !ItemsOnCanvas)
        {
            itemMenuShown = false;
        }
        if (viewMenuShown && !SheetOnCanvas)
        {
            viewMenuShown = false;
        }
        if (pickShown && (session.Mode != StartupMenuMode.ChoosePartyMember || session.CharacterCreation is not null))
        {
            pickShown = false;
        }
        if (yesNoShown && !ItemConfirmationOnCanvas && (session.CharacterCreation is not null || session.Mode is not (StartupMenuMode.ConfirmDrop or
                StartupMenuMode.ConfirmExit or StartupMenuMode.ConfirmCharacterSaveOverwrite or StartupMenuMode.ConfirmTraining)))
        {
            yesNoShown = false;
        }
        if (wordsShown && (session.CharacterCreation is not null || session.Mode is not (StartupMenuMode.ChoosePartySave or
                StartupMenuMode.ChoosePartySaveSlot or StartupMenuMode.ConfirmKnightPromotion)))
        {
            wordsShown = false;
        }
    }

    /// <summary>
    /// Keeps the one-line word menu in step with the session while it asks the party save slot or the Knight promotion words.
    /// False when it does not apply.
    /// </summary>
    private bool SyncWords()
    {
        if (menuText is null || playDemoVisible || session.CharacterCreation is not null)
        {
            wordsShown = false;
            return false;
        }
        string query;
        IReadOnlyList<string> labels;
        switch (session.Mode)
        {
            case StartupMenuMode.ChoosePartySave or StartupMenuMode.ChoosePartySaveSlot:
                query = session.Mode == StartupMenuMode.ChoosePartySave ? "Load Which Game: " : "Save Which Game: ";
                labels = session.DialogOptions.Select(option => option[^1].ToString()).ToArray();
                break;
            case StartupMenuMode.ConfirmKnightPromotion:
                query = string.Empty;
                labels = session.DialogOptions;
                break;
            default:
                wordsShown = false;
                return false;
        }
        if (labels.Count == 0)
        {
            wordsShown = false;
            return false;
        }
        wordsPrompt ??= new WordsPrompt(menuText);
        var signature = query + "\u0001" + string.Join(' ', labels);
        if (!wordsShown || !wordsPrompt.IsOpen || wordsPrompt.Signature != signature)
        {
            wordsPrompt.Open(menuCanvas, query, labels, session.Selection);
        }
        wordsShown = true;
        return true;
    }

    private void UpdateWords(
        KeyboardState keyboard,
        MouseState mouse,
        int viewportX,
        int viewportY,
        int viewportWidth,
        int viewportHeight)
    {
        var answer = new WordsAnswer(-1, false);
        if (pointer.IsPressed(true) &&
            pointerMapper.TryMap(mouse.X, mouse.Y, viewportX, viewportY, viewportWidth, viewportHeight, out var column, out var row))
        {
            answer = wordsPrompt!.PressClick(menuCanvas, column, row);
        }
        else if (MenuKeyOf(keyboard) is { } key)
        {
            answer = wordsPrompt!.PressKey(menuCanvas, key.Character, key.Extended);
        }
        if (answer.Cancelled)
        {
            session.Cancel();
        }
        else if (answer.Chosen >= 0)
        {
            session.MoveSelection(answer.Chosen - session.Selection);
            session.Activate();
        }
    }

    /// <summary>
    /// Keeps the Yes/No prompt (menucore.pas:YesNoMenu) in step with the session while it asks a confirmation on the bottom line:
    /// drop, quit, overwrite a character file, train. False when it does not apply.
    /// </summary>
    /// <summary>The question after an item action (Drop It? / Is It a Deal? / is it Okay to lose it?), once its message has been shown.</summary>
    private bool ItemConfirmationOnCanvas =>
        menuText is not null && !playDemoVisible && session.CharacterCreation is null && session.Mode == StartupMenuMode.ViewCharacter &&
        session.CharacterView is { Mode: CharacterViewMode.Confirmation, SelectedItem: not null } && itemConfirmationText.Complete;

    private bool SyncYesNo()
    {
        var itemQuestion = ItemConfirmationOnCanvas;
        if (!itemQuestion && (menuText is null || playDemoVisible || session.CharacterCreation is not null ||
            session.Mode is not (StartupMenuMode.ConfirmDrop or StartupMenuMode.ConfirmExit or
                StartupMenuMode.ConfirmCharacterSaveOverwrite or StartupMenuMode.ConfirmTraining)))
        {
            yesNoShown = false;
            return false;
        }
        var question = itemQuestion
            ? session.CharacterView!.ConfirmationPrompt
            : session.Mode == StartupMenuMode.ConfirmTraining
                ? "Do you wish to train? "
                : session.MainMenuConfirmationPrompt;
        yesNoPrompt ??= new YesNoPrompt(menuText!);
        if (!yesNoShown || !yesNoPrompt.IsOpen || yesNoPrompt.Query != question)
        {
            var current = itemQuestion ? session.CharacterView!.Selection : session.Selection;
            yesNoPrompt.Open(menuCanvas, question, Math.Clamp(current, 0, 1));
        }
        yesNoShown = true;
        return true;
    }

    private void UpdateYesNo(
        KeyboardState keyboard,
        MouseState mouse,
        int viewportX,
        int viewportY,
        int viewportWidth,
        int viewportHeight)
    {
        bool? answer = null;
        if (pointer.IsPressed(true) &&
            pointerMapper.TryMap(mouse.X, mouse.Y, viewportX, viewportY, viewportWidth, viewportHeight, out var column, out var row))
        {
            answer = yesNoPrompt!.PressClick(menuCanvas, column, row);
        }
        else if (MenuKeyOf(keyboard) is { } key)
        {
            answer = yesNoPrompt!.PressKey(menuCanvas, key.Character, key.Extended);
        }
        if (answer is { } yes)
        {
            // Activate reads Selection: 0 is Yes, 1 is No.
            if (ItemConfirmationOnCanvas)
            {
                var view = session.CharacterView!;
                view.MoveSelection((yes ? 0 : 1) - view.Selection);
            }
            else
            {
                session.MoveSelection((yes ? 0 : 1) - session.Selection);
            }
            session.Activate();
        }
    }

    /// <summary>
    /// Keeps the "Pick Character" menu (viewchar.pas:PickCharacter) in step with the session: it is up while the session chooses a
    /// party member. False when it does not apply.
    /// </summary>
    private bool SyncPartyPick()
    {
        if (menuText is null || playDemoVisible || session.CharacterCreation is not null ||
            session.Mode != StartupMenuMode.ChoosePartyMember || session.Party.Members.Count == 0)
        {
            pickShown = false;
            return false;
        }
        pickMenu ??= new PartyPickMenu(menuText);
        if (!pickShown || !pickMenu.IsOpen)
        {
            pickMenu.Open(menuCanvas, session.Party.Members.Count, session.Selection);
        }
        pickShown = true;
        return true;
    }

    private void UpdatePartyPick(
        KeyboardState keyboard,
        MouseState mouse,
        int viewportX,
        int viewportY,
        int viewportWidth,
        int viewportHeight)
    {
        PartyPickAnswer? answer = null;
        if (pointer.IsPressed(true) &&
            pointerMapper.TryMap(mouse.X, mouse.Y, viewportX, viewportY, viewportWidth, viewportHeight, out var column, out var row))
        {
            answer = pickMenu!.PressClick(menuCanvas, column, row, session.Selection);
        }
        else if (MenuKeyOf(keyboard) is { } key)
        {
            answer = pickMenu!.PressKey(menuCanvas, key.Character, key.Extended, session.Selection);
        }
        switch (answer?.Kind)
        {
            case PartyPickKind.Select:
                if (session.PartyPickActionSelection != 0)
                {
                    session.MovePartyPickAction(1);
                }
                session.Activate();
                break;
            case PartyPickKind.Exit:
                session.Cancel();
                break;
            case PartyPickKind.Previous:
                session.MoveSelection(-1);
                break;
            case PartyPickKind.Next:
                session.MoveSelection(1);
                break;
            case PartyPickKind.MoveTo:
                session.MoveSelection(answer.Index - session.Selection);
                break;
        }
    }

    /// <summary>
    /// Keeps the shared list in step with the session: it is up while the party menu is, and opens again when the session returns to it
    /// or its rows change (the party menu offers other functions with and without a party). False when it does not apply.
    /// </summary>
    private bool SyncMainList()
    {
        var layout = session.Mode switch
        {
            StartupMenuMode.MainMenu => StartupMenuList.MainMenu,
            StartupMenuMode.ChooseSavedCharacter => StartupMenuList.AddCharacter,
            _ => null,
        };
        if (menuText is null || playDemoVisible || session.CharacterCreation is not null || layout is null)
        {
            mainListShown = false;
            return false;
        }
        var labels = session.Mode == StartupMenuMode.MainMenu
            ? session.Options.Select(option => option.Label).ToArray()
            : session.DialogOptions.ToArray();
        var signature = string.Join('|', labels);
        mainList ??= new StartupMenuList(menuText);
        if (!mainListShown || !ReferenceEquals(layout, mainListLayout) || !mainList.IsOpen || signature != mainListSignature)
        {
            // The page is kept when the same list opens again after a choice, as the source's page top is (GDVars.menuVerticalTop).
            var top = mainListShown && ReferenceEquals(layout, mainListLayout) ? mainList.Top : 0;
            mainListLayout = layout;
            mainListSignature = signature;
            mainList.Open(menuCanvas, layout, labels, top, session.Selection);
        }
        mainListShown = true;
        return true;
    }

    private void UpdateMainList(
        KeyboardState keyboard,
        MouseState mouse,
        int viewportX,
        int viewportY,
        int viewportWidth,
        int viewportHeight)
    {
        VerticalMenuResult? result = null;
        if (pointer.IsPressed(true) &&
            pointerMapper.TryMap(mouse.X, mouse.Y, viewportX, viewportY, viewportWidth, viewportHeight, out var column, out var row))
        {
            result = mainList!.PressClick(menuCanvas, column, row);
        }
        else if (Pressed(keyboard, Keys.F1))
        {
            // A key of the port (no counterpart in chargen.pas:MainMenu): F1 starts character creation.
            session.BeginCharacterCreation();
            return;
        }
        else if (MenuKeyOf(keyboard) is { } key)
        {
            result = mainList!.PressKey(menuCanvas, key.Character, key.Extended);
        }
        if (result is not { } answer)
        {
            return;
        }
        if (session.Mode == StartupMenuMode.ChooseSavedCharacter)
        {
            // chargen.pas:1190-1191: only Enter or the word Add adds the character under the cursor; the loop ends on Exit or Escape.
            if (answer.Row is { } picked)
            {
                if (answer.Key == 0)
                {
                    if (session.SavedCharacterActionSelection != 0)
                    {
                        session.MoveSavedCharacterAction(1);
                    }
                    session.MoveSelection(picked - session.Selection);
                    session.Activate();
                }
            }
            else
            {
                session.Cancel();
            }
            return;
        }
        if (answer.Row is { } chosen)
        {
            session.MoveSelection(chosen - session.Selection);
            session.Activate();
        }
        else
        {
            // chargen.pas:180-182 dereferences a nil selection on Escape (a source defect); the port asks to exit, as it always did.
            session.Cancel();
        }
    }

    /// <summary>True while the Play / Demo menu is on row 24 of the shared canvas.</summary>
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

    private void DrawMainMenu(MonoGameTextScreen screen)
    {
        if (RosterOnCanvas)
        {
            DrawRosterOnCanvas();
        }
        else if (session.Party.Members.Count > 0)
        {
            DrawPartyRoster(screen);
        }

        var choosingCharacter =
            session.Mode == StartupMenuMode.ChoosePartyMember;
        var confirming = session.Mode is
            StartupMenuMode.ConfirmDrop or
            StartupMenuMode.ConfirmExit or
            StartupMenuMode.ConfirmCharacterSaveOverwrite;
        var enteringSaveName =
            session.Mode ==
            StartupMenuMode.EnterCharacterSaveName;
        var menuSelection =
            choosingCharacter || confirming || enteringSaveName
            ? session.PartyPickMenuSelection
            : session.Selection;
        if (session.Mode == StartupMenuMode.MainMenu && mainListShown)
        {
            // The list and the bottom line are the shared menu's, in the canvas (SharedMenuRegions).
            return;
        }
        for (var index = 0;
             index < session.Options.Count;
             index++)
        {
            var active = index == menuSelection;
            screen.Write(
                9,
                12 + index,
                active ? (byte)0 : MenuColor,
                active ? HighlightColor : (byte)0,
                session.Options[index].Label);
        }

        if (choosingCharacter && pickShown)
        {
            // The bottom line is the shared menu's, in the canvas (SharedMenuRegions).
            return;
        }
        if (confirming && yesNoShown)
        {
            // The bottom line is the shared menu's, in the canvas (SharedMenuRegions).
            return;
        }
        var query = choosingCharacter
            ? "Pick Character "
            : confirming
                ? session.MainMenuConfirmationPrompt
                : enteringSaveName
                    ? "New file name: "
                    : "Choose a FUNCTION ";
        screen.Write(
            0,
            24,
            QueryColor,
            0,
            query);
        if (choosingCharacter)
        {
            DrawHorizontalOptions(
                screen,
                ["Select", "Exit"],
                session.PartyPickActionSelection,
                query.Length);
        }
        else if (confirming)
        {
            DrawHorizontalOptions(
                screen,
                session.DialogOptions,
                session.Selection,
                query.Length);
        }
        else if (enteringSaveName)
        {
            const string prompt = "New file name: ";
            screen.Write(
                0,
                24,
                MenuColor,
                0,
                prompt);
            screen.Write(
                prompt.Length,
                24,
                HighlightColor,
                0,
                Truncate(
                    session.TextInput,
                    40 - prompt.Length));
            return;
        }
        else
        {
            screen.Write(
                query.Length,
                24,
                0,
                HighlightColor,
                "Select");
        }
    }

    private void DrawPartyRoster(
        MonoGameTextScreen screen,
        Character? highlighted = null)
    {
        DrawPartyRoster(
            screen,
            session.Party,
            highlighted,
            baseItems);
    }

    private static void DrawPartyRoster(
        MonoGameTextScreen screen,
        Party party,
        Character? highlighted = null,
        BaseItemCatalog? baseItems = null) =>
        MonoGamePresentationHelpers.DrawPartyRoster(
            screen,
            party,
            highlighted,
            baseItems,
            panelColumn: 1);

    private void DrawSaveSlotMenu(MonoGameTextScreen screen)
    {
        if (wordsShown)
        {
            return;
        }
        var loading =
            session.Mode == StartupMenuMode.ChoosePartySave;
        var query = loading
            ? "Load Which Game: "
            : "Save Which Game: ";
        screen.Write(
            0,
            24,
            QueryColor,
            0,
            query);
        var column = query.Length;
        foreach (var (option, index) in
                 session.DialogOptions.Select(
                     (option, index) => (option, index)))
        {
            var label = option[^1].ToString();
            var active = index == session.Selection;
            screen.Write(
                column,
                24,
                active ? (byte)0 : MenuColor,
                active ? HighlightColor : (byte)0,
                label);
            column += 2;
        }
    }

    private void DrawSavedCharacterMenu(
        SpriteBatch spriteBatch,
        MonoGameTextScreen screen)
    {
        DrawWindowFrame(
            spriteBatch,
            screen);
        if (mainListShown)
        {
            // The list and the bottom line are the shared menu's, in the canvas (SharedMenuRegions).
            return;
        }
        for (var index = 0;
             index < session.DialogOptions.Count;
             index++)
        {
            var active = index == session.Selection;
            screen.Write(
                1,
                2 + index,
                active ? (byte)0 : MenuColor,
                active ? HighlightColor : (byte)0,
                Truncate(
                    session.DialogOptions[index],
                    38));
        }
        const string query = "Add a character: ";
        screen.Write(
            0,
            24,
            QueryColor,
            0,
            query);
        DrawHorizontalOptions(
            screen,
            ["Add", "Exit"],
            session.SavedCharacterActionSelection,
            query.Length);
    }

    private void DrawDialog(MonoGameTextScreen screen)
    {
        if (session.Mode is
            StartupMenuMode.ChoosePartySave or
            StartupMenuMode.ChoosePartySaveSlot)
        {
            DrawSaveSlotMenu(screen);
            return;
        }
        if (yesNoShown)
        {
            // The question is the shared menu's, in the canvas (SharedMenuRegions).
            return;
        }

        screen.Write(
            2,
            3,
            QueryColor,
            0,
            Truncate(session.DialogTitle.ToUpperInvariant(), 36));
        if (session.Mode is StartupMenuMode.EnterModifiedName or
            StartupMenuMode.EnterCharacterSaveName)
        {
            screen.Write(
                2,
                6,
                MenuColor,
                0,
                Truncate(session.TextInput + "_", 36));
            screen.Write(
                2,
                8,
                8,
                0,
                "ENTER CONFIRM  ESC CANCEL");
        }
        else
        {
            for (var index = 0;
                 index < session.DialogOptions.Count;
                 index++)
            {
                var active = index == session.Selection;
                screen.Write(
                    3,
                    5 + index,
                    active ? (byte)0 : MenuColor,
                    active ? HighlightColor : (byte)0,
                    $"{index + 1,2} " +
                    Truncate(session.DialogOptions[index], 32));
            }
            screen.Write(
                2,
                22,
                8,
                0,
                session.Mode == StartupMenuMode.ModifyCharacter
                    ? "LEFT/RIGHT ADJUST  ENTER SELECT"
                    : "UP/DOWN SELECT  ENTER CONFIRM");
        }

    }

    private void DrawTrainingConfirmation(
        MonoGameTextScreen screen,
        Character character)
    {
        screen.Write(
            4,
            4,
            CreatureNameColor.For(character),
            0,
            Truncate(character.Identity.Name, 15));
        screen.Write(
            4 + Math.Min(character.Identity.Name.Length, 15),
            4,
            MenuColor,
            0,
            " will become:");
        var row = 5;
        foreach (var line in session.TrainingLines.Take(6))
        {
            screen.Write(
                6,
                row++,
                MenuColor,
                0,
                Truncate(line, 32));
        }
        if (yesNoShown)
        {
            return;
        }
        const string query = "Do you wish to train? ";
        screen.Write(0, 24, 14, 0, query);
        DrawHorizontalOptions(
            screen,
            session.DialogOptions,
            session.Selection,
            query.Length);
    }

    private void DrawKnightPromotion(
        MonoGameTextScreen screen,
        Character character)
    {
        var nameColumn =
            19 - character.Identity.Name.Length / 2;
        screen.Write(
            Math.Max(1, nameColumn),
            3,
            MenuColor,
            0,
            Truncate(character.Identity.Name, 38));
        screen.Write(
            7,
            5,
            MenuColor,
            0,
            "is petitioning to become a");
        var order = character.Identity.KnightOrder == 1
            ? "Sword"
            : "Rose";
        screen.Write(
            10,
            7,
            MenuColor,
            0,
            $"Knight Of The {order}");
        var status = session.Status;
        if (status.Length > 0)
        {
            screen.Write(
                Math.Max(
                    1,
                    (40 - Math.Min(status.Length, 38)) / 2),
                9,
                MenuColor,
                0,
                Truncate(status, 38));
        }
        if (session.DialogOptions[0] == "Change")
        {
            screen.Write(
                10,
                11,
                MenuColor,
                0,
                $"Knight Of The {order}");
        }
        if (wordsShown)
        {
            return;
        }
        DrawHorizontalOptions(
            screen,
            session.DialogOptions,
            session.Selection);
    }

    private void DrawModificationScreen(
        SpriteBatch spriteBatch,
        MonoGameTextScreen screen,
        Character character)
    {
        DrawCharacterSheetFrame(
            spriteBatch,
            screen);
        var sheet = new CharacterSheetBuilder()
            .Build(character);
        sheet = sheet with
        {
            Name = session.TextInput,
        };
        DrawCharacterSheet(screen, sheet);

        if (session.Selection != 6)
        {
            screen.ClearArea(1, 1, 17, 1);
            for (var index = 0;
                 index < Math.Min(
                     session.TextInput.Length,
                     15);
                 index++)
            {
                screen.Write(
                    1 + index,
                    1,
                    MenuColor,
                    0,
                    session.TextInput[index].ToString());
            }
        }
        if (session.Selection < 6)
        {
            var ability = (Ability)session.Selection;
            var row = sheet.Abilities
                .Select((value, index) => (value, index))
                .Single(pair =>
                    pair.value.Ability == ability)
                .index;
            var stat = sheet.Abilities[row];
            var exceptional =
                ability == Ability.Strength &&
                stat.Current == 18 &&
                stat.ExceptionalStrength > 0
                    ? $"({stat.ExceptionalStrengthText})"
                    : string.Empty;
            screen.ClearArea(5, 9 + row, 8, 1);
            screen.Write(
                5,
                9 + row,
                13,
                0,
                $"{stat.Current,2}{exceptional}");
            if (stat.Modified ||
                stat.ModifiedExceptionalStrength)
            {
                screen.Write(
                    12,
                    9 + row,
                    13,
                    0,
                    "*");
            }
        }
        else if (session.Selection == 7)
        {
            screen.Write(
                31,
                3,
                13,
                0,
                $"{sheet.CurrentHitPoints}/" +
                $"{sheet.MaximumHitPoints}");
        }
        else
        {
            screen.ClearArea(1, 1, 17, 1);
            for (var index = 0;
                 index < Math.Min(
                     session.TextInput.Length,
                     15);
                 index++)
            {
                screen.Write(
                    1 + index,
                    1,
                    13,
                    0,
                    session.TextInput[index].ToString());
            }
            var cursorCharacter =
                session.ModificationCursor <
                    session.TextInput.Length
                    ? session.TextInput[
                        session.ModificationCursor]
                    : ' ';
            screen.Write(
                1 + session.ModificationCursor,
                1,
                15,
                0,
                cursorCharacter == ' '
                    ? "%"
                    : cursorCharacter.ToString());
        }

        const string query = "Modify: ";
        screen.Write(
            0,
            24,
            QueryColor,
            0,
            query);
        DrawHorizontalOptions(
            screen,
            ["Add", "Subtract", "Keep", "Exit"],
            session.ModificationActionSelection,
            query.Length);
    }

    private void DrawCharacterCreation(
        SpriteBatch spriteBatch,
        MonoGameTextScreen screen,
        CharacterCreationSession creation)
    {
        if (creation.Step <= CharacterCreationStep.Alignment)
        {
            screen.Write(
                1,
                2,
                QueryColor,
                0,
                creation.Title);
            for (var index = 0;
                 index < creation.Options.Count;
                 index++)
            {
                var active = index == creation.Selection;
                screen.Write(
                    1,
                    3 + index,
                    active ? (byte)0 : MenuColor,
                    active ? HighlightColor : (byte)0,
                    "  " + creation.Options[index]);
            }
            DrawHorizontalOptions(
                screen,
                ["Select", "Exit"],
                creation.ActionSelection);
            return;
        }

        if (creation.Candidate is not { } candidate)
        {
            return;
        }
        if (creation.Step == CharacterCreationStep.Appearance &&
            creation.Appearance is { } appearance)
        {
            DrawWindowFrame(
                spriteBatch,
                screen);
            DrawCharacterAppearance(
                spriteBatch,
                screen,
                appearance);
            return;
        }
        DrawCharacterSheetFrame(
            spriteBatch,
            screen);
        var sheet = new CharacterSheetBuilder()
            .Build(candidate);
        if (creation.Step == CharacterCreationStep.Confirm)
        {
            sheet = sheet with { Name = string.Empty };
        }
        else if (creation.Step is CharacterCreationStep.Name or
                 CharacterCreationStep.Save)
        {
            sheet = sheet with { Name = creation.Name };
        }
        DrawCharacterSheet(screen, sheet);

        if (creation.Step == CharacterCreationStep.Confirm)
        {
            const string query = "Reroll stats? ";
            screen.Write(
                0,
                24,
                QueryColor,
                0,
                query);
            DrawHorizontalOptions(
                screen,
                ["Yes", "No"],
                creation.Selection,
                query.Length);
        }
        else if (creation.Step == CharacterCreationStep.Name)
        {
            const string prompt = "Character name: ";
            screen.Write(
                0,
                24,
                QueryColor,
                0,
                prompt);
            screen.Write(
                prompt.Length,
                24,
                HighlightColor,
                0,
                Truncate(
                    creation.Name,
                    40 - prompt.Length));
        }
        else
        {
            var query = creation.Step ==
                CharacterCreationStep.SaveConflict
                    ? $"Overwrite " +
                      $"{CharacterCreationSession.SaveFileStem(creation.Name)}? "
                    : $"Save {creation.Name}? ";
            screen.Write(
                0,
                24,
                QueryColor,
                0,
                Truncate(query, 40));
            DrawHorizontalOptions(
                screen,
                ["Yes", "No"],
                creation.Selection,
                query.Length);
        }

        if (creation.Status.Length > 0)
        {
            screen.Write(
                1,
                22,
                12,
                0,
                Truncate(creation.Status, 36));
        }
    }

    private void DrawCharacterView(
        SpriteBatch spriteBatch,
        MonoGameTextScreen screen,
        CharacterViewSession view)
    {
        if (ItemsOnCanvas)
        {
            frameRenderer.DrawTitleInset(
                spriteBatch,
                screen,
                session.TopJunctions.First,
                session.TopJunctions.Second,
                session.TopJunctions.Third);
            DrawItemMenu(screen, view, drawActions: false, drawRows: false);
            return;
        }
        if (SheetOnCanvas)
        {
            frameRenderer.DrawCharacterSheetFrame(
                spriteBatch,
                screen,
                session.TopJunctions.First,
                session.TopJunctions.Second,
                session.TopJunctions.Third);
            DrawSheetOnCanvas(view);
            if (view.Mode == CharacterViewMode.Sheet)
            {
                if (!viewMenuShown)
                {
                    DrawHorizontalOptions(screen, view.Options, view.Selection);
                }
            }
            else if (view.Mode == CharacterViewMode.MoneyAmount)
            {
                DrawAmountPromptOnCanvas(view);
            }
            return;
        }
        DrawCharacterView(
            spriteBatch,
            screen,
            view,
            frameRenderer,
            session.Party,
            itemConfirmationText,
            baseItems,
            session.TopJunctions,
            promptOnCanvas: ItemConfirmationOnCanvas && yesNoShown);
    }

    internal static void DrawCharacterView(
        SpriteBatch spriteBatch,
        MonoGameTextScreen screen,
        CharacterViewSession view,
        MonoGameFrameRenderer frameRenderer,
        Party party,
        TextRevealState confirmationText,
        BaseItemCatalog? baseItems = null,
        (int First, int Second, int Third) topJunctions =
            default,
        bool promptOnCanvas = false)
    {
        if (view.Mode == CharacterViewMode.Sheet)
        {
            frameRenderer.DrawCharacterSheetFrame(
                spriteBatch,
                screen,
                topJunctions.First,
                topJunctions.Second,
                topJunctions.Third);
            DrawCharacterSheet(screen, view);
            DrawHorizontalOptions(
                screen,
                view.Options,
                view.Selection);
            return;
        }
        if (view.Mode is CharacterViewMode.ItemTarget or
            CharacterViewMode.MoneyTarget or
            CharacterViewMode.HealTarget)
        {
            frameRenderer.DrawWindowFrame(
                spriteBatch,
                screen,
                junction0: topJunctions.First,
                junction1: topJunctions.Second,
                junction2: topJunctions.Third);
            DrawPartyRoster(
                screen,
                party,
                view.Mode == CharacterViewMode.ItemTarget
                    ? view.CurrentItemTarget
                    : view.Mode == CharacterViewMode.HealTarget
                        ? view.CurrentHealTarget
                        : view.CurrentMoneyTarget,
                baseItems: baseItems);
            var query = view.Mode == CharacterViewMode.ItemTarget
                ? "Trade with Whom? "
                : view.Mode == CharacterViewMode.HealTarget
                    ? "Heal whom? "
                    : "Trade to? ";
            screen.Write(
                0,
                24,
                QueryColor,
                0,
                query);
            DrawHorizontalOptions(
                screen,
                ["Select", "Exit"],
                view.MoneyActionSelection,
                query.Length);
            return;
        }
        if (view.Mode is CharacterViewMode.MoneyTypes or
            CharacterViewMode.MoneyAmount)
        {
            frameRenderer.DrawCharacterSheetFrame(
                spriteBatch,
                screen,
                topJunctions.First,
                topJunctions.Second,
                topJunctions.Third);
            DrawCharacterSheet(screen, view);
            DrawMoneySelection(screen, view);
            return;
        }

        frameRenderer.DrawTitleInset(
            spriteBatch,
            screen,
            topJunctions.First,
            topJunctions.Second,
            topJunctions.Third);
        if (view.SpellMenu is { } spellMenu &&
            view.SpellCommands is { } spellCommands)
        {
            DrawSpellMenu(
                screen,
                view.Character,
                view.Title,
                spellMenu,
                spellCommands);
            return;
        }
        if (view.Mode != CharacterViewMode.Items &&
            (view.Mode != CharacterViewMode.Confirmation ||
             view.SelectedItem is null))
        {
            screen.Write(
                2,
                1,
                QueryColor,
                0,
                Truncate(view.Title, 36));
        }
        if (view.Mode == CharacterViewMode.Items)
        {
            DrawItemMenu(screen, view);
        }
        else if (view.Mode == CharacterViewMode.Confirmation)
        {
            if (view.SelectedItem is not null)
            {
                DrawItemMenu(
                    screen,
                    view,
                    drawActions: false);
                DrawItemConfirmation(
                    screen,
                    view,
                    confirmationText,
                    promptOnCanvas);
                return;
            }
            DrawHorizontalOptions(
                screen,
                view.Options,
                view.Selection);
        }
        else
        {
            DrawVerticalOptions(screen, view);
        }
        if (view.Mode is not CharacterViewMode.Items and not
                CharacterViewMode.Confirmation)
        {
            screen.Write(
                2,
                24,
                8,
                0,
                "UP/DOWN SELECT  ENTER  ESC BACK");
        }
    }

    private void DrawCharacterAppearance(
        SpriteBatch spriteBatch,
        MonoGameTextScreen screen,
        CharacterAppearanceSession appearance)
    {
        appearanceRenderer.Draw(spriteBatch, screen, appearance);
        if (appearance.Mode ==
            CharacterAppearanceMode.Confirmation)
        {
            // chargen.pas:1486-1488: ClearBottomLine, then YesNoMenu.
            BottomLine.Clear(screen);
            const string query = "Is this icon ok? ";
            screen.Write(
                0,
                24,
                QueryColor,
                0,
                query);
            DrawHorizontalOptions(
                screen,
                appearance.Options,
                appearance.Selection,
                query.Length);
        }
        else
        {
            DrawHorizontalOptions(
                screen,
                appearance.Options,
                appearance.Selection);
        }
    }

    private static void DrawCharacterSheet(
        MonoGameTextScreen screen,
        CharacterViewSession view) =>
        DrawCharacterSheet(screen, view.Sheet);

    internal static void DrawCharacterSheet(
        MonoGameTextScreen screen,
        CharacterSheetView sheet)
    {
        screen.Write(
            1,
            1,
            sheet.NameColor,
            0,
            Truncate(sheet.Name, 17));
        screen.Write(
            20,
            1,
            15,
            0,
            "STATUS:");
        screen.Write(
            27,
            1,
            10,
            0,
            Truncate(sheet.Status, 11));
        screen.Write(1, 3, 15, 0, sheet.Gender);
        screen.Write(
            8,
            3,
            15,
            0,
            $"{sheet.Age} YEARS");
        screen.Write(
            1,
            4,
            15,
            0,
            Truncate(sheet.Alignment, 18));
        screen.Write(
            20,
            4,
            15,
            0,
            Truncate(sheet.Race, 18));
        screen.Write(
            1,
            5,
            15,
            0,
            Truncate(sheet.CharacterClass, 36));
        screen.Write(1, 7, 15, 0, "LEVEL");
        screen.Write(7, 7, 10, 0, sheet.Levels);
        screen.Write(
            20,
            7,
            15,
            0,
            $"EXPERIENCE {sheet.Experience}");
        foreach (var (ability, index) in
                 sheet.Abilities.Select((row, index) => (row, index)))
        {
            var label = ability.Ability.ToString()[..3].ToUpperInvariant();
            var strength = ability.Ability == Ability.Strength &&
                ability.Current == 18 &&
                ability.ExceptionalStrength > 0
                    ? $"({ability.ExceptionalStrengthText})"
                    : string.Empty;
            screen.Write(
                1,
                9 + index,
                10,
                0,
                $"{label} ");
            screen.Write(
                5,
                9 + index,
                10,
                0,
                $"{ability.Current,2}{strength}");
            if (ability.Modified ||
                ability.ModifiedExceptionalStrength)
            {
                screen.Write(
                    12,
                    9 + index,
                    10,
                    0,
                    "*");
            }
        }
        foreach (var (money, index) in
                 sheet.Money.Select((row, index) => (row, index)))
        {
            screen.Write(
                20,
                9 + index,
                10,
                0,
                Truncate(money.Type.ToString(), 10));
            var amount = money.Amount.ToString();
            screen.Write(
                38 - amount.Length,
                9 + index,
                10,
                0,
                amount);
        }
        screen.Write(20, 3, 15, 0, "HIT POINTS ");
        screen.Write(
            31,
            3,
            10,
            0,
            $"{sheet.CurrentHitPoints}/{sheet.MaximumHitPoints}");
        screen.Write(1, 17, 15, 0, "ARMOR CLASS");
        var armorColumn = 18 - sheet.ArmorClass
            .ToString()
            .Length;
        screen.Write(
            armorColumn,
            17,
            10,
            0,
            sheet.ArmorClass.ToString());
        screen.Write(20, 17, 15, 0, "ENCUMBRANCE");
        screen.Write(
            33,
            17,
            10,
            0,
            CharacterSheetBuilder.RightAlign(
                sheet.Encumbrance.ToString(),
                5));
        screen.Write(1, 18, 15, 0, "THAC0");
        screen.Write(
            16,
            18,
            10,
            0,
            CharacterSheetBuilder.RightAlign(
                sheet.Thac0.ToString(),
                2));
        screen.Write(20, 18, 15, 0, "MOVEMENT");
        screen.Write(
            35,
            18,
            10,
            0,
            CharacterSheetBuilder.RightAlign(
                sheet.Movement.ToString(),
                3));
        screen.Write(1, 19, 15, 0, "DAMAGE");
        screen.Write(
            11,
            19,
            10,
            0,
            CharacterSheetBuilder.RightAlign(
                sheet.Damage,
                7));
        if (sheet.WeaponName is not null)
        {
            screen.Write(
                1,
                21,
                MenuColor,
                0,
                Truncate(sheet.WeaponName, 37));
        }
        if (sheet.ArmorName is not null)
        {
            screen.Write(
                1,
                22,
                MenuColor,
                0,
                Truncate(sheet.ArmorName, 37));
        }
    }

    private void UpdateMenuToast(double elapsedSeconds) =>
        menuToast.Update(ActiveMenuToast(), elapsedSeconds);

    private string ActiveMenuToast()
    {
        var status = session.Mode == StartupMenuMode.ViewCharacter
            ? session.CharacterView?.Status ?? string.Empty
            : session.Status;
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

    /// <summary>
    /// menucore.pas:DrawPage and HighlightLine (lines 520-566): the
    /// members of the current page in MenuVertical's window (columns 1-38,
    /// rows 5-22), labels in the query color.
    /// </summary>
    internal static void DrawSpellList(
        MonoGameTextScreen screen,
        LabeledVerticalMenu menu)
    {
        const int left = 1;
        const int top = 5;
        const int width = 38;
        var visible = menu.VisibleMembers;
        for (var row = 0; row < visible.Count; row++)
        {
            var member = visible[row];
            var text = Truncate(member.Text, width);
            if (menu.FirstVisible + row == menu.Selection)
            {
                // HighlightLine: the text without its leading and
                // trailing spaces, inverse in the highlight color.
                var start = text.Length - text.TrimStart().Length;
                var trimmed = text.Trim();
                if (start > 0)
                {
                    screen.Write(left, top + row, MenuColor, 0, text[..start]);
                }
                screen.Write(left + start, top + row, 0, HighlightColor, trimmed);
                continue;
            }
            screen.Write(
                left,
                top + row,
                member.IsLabel ? QueryColor : MenuColor,
                0,
                text);
        }
    }

    /// <summary>
    /// viewchar.pas:SpellMenu (lines 1145-1147): the possessive name
    /// (charhlp.pas:DisplayCreatureName) and "Spells in Memory" on row 1,
    /// the list in MenuVertical's window (columns 1-38, rows 5-22) with
    /// labels in the query color, and its command row on row 24.
    /// </summary>
    private static void DrawSpellMenu(
        MonoGameTextScreen screen,
        Character character,
        string title,
        LabeledVerticalMenu menu,
        HorizontalMenuSession commands,
        string query = "")
    {
        var name = character.Identity.Name;
        var nameColor = CreatureNameColor.For(character);
        screen.Write(1, 1, nameColor, 0, Truncate(name, 34));
        screen.Write(1 + name.Length, 1, nameColor, 0, "'s");
        if (name.Length + 4 < 40)
        {
            screen.Write(
                name.Length + 4,
                1,
                MenuColor,
                0,
                Truncate(title, 40 - name.Length - 4));
        }

        DrawSpellList(screen, menu);

        // menucore.pas:MenuHorizontal draws the query, then the menu, on
        // row 24 (SpellSelection's 'Choose Spell: ').
        if (query.Length > 0)
        {
            screen.Write(0, 24, QueryColor, 0, query);
        }
        var commandText = commands.Text;
        for (var column = 0;
             column < Math.Min(commandText.Length, 40 - query.Length);
             column++)
        {
            var (foreground, background) =
                commands.ColorAt(column, MenuColor, HighlightColor);
            screen.Write(
                query.Length + column,
                24,
                foreground,
                background,
                commandText[column].ToString());
        }
    }

    internal static void DrawVerticalOptions(
        MonoGameTextScreen screen,
        CharacterViewSession view)
    {
        for (var index = 0; index < view.Options.Count; index++)
        {
            var active = index == view.Selection;
            screen.Write(
                2,
                4 + index,
                active ? (byte)0 : MenuColor,
                active ? HighlightColor : (byte)0,
                Truncate(
                    $"{index + 1,2} {view.Options[index]}",
                    36));
        }
    }

    internal static void DrawMoneySelection(
        MonoGameTextScreen screen,
        CharacterViewSession view)
    {
        // menucore.pas:MenuVertical, line 493: the coin menu clears its
        // window (20,9)-(38,15), the sheet's money box, before drawing.
        screen.ClearArea(20, 9, 19, 7);
        for (var index = 0; index < view.MoneyRows.Count; index++)
        {
            var active = index == view.Selection;
            screen.Write(
                20,
                9 + index,
                active ? (byte)0 : MenuColor,
                active ? HighlightColor : (byte)0,
                Truncate(view.MoneyRows[index], 19));
        }
        if (view.Mode == CharacterViewMode.MoneyAmount)
        {
            var prompt = view.MoneyAmountPrompt;
            screen.Write(
                0,
                24,
                MenuColor,
                0,
                Truncate(
                    prompt + view.TextInput,
                    40));
            return;
        }
        const string query = "Select type of coin ";
        screen.Write(
            0,
            24,
            QueryColor,
            0,
            query);
        DrawHorizontalOptions(
            screen,
            ["Select", "Exit"],
            view.MoneyActionSelection,
            query.Length + 1);
    }

    internal static void DrawItemMenu(
        MonoGameTextScreen screen,
        CharacterViewSession view,
        bool drawActions = true,
        bool drawRows = true)
    {
        screen.Write(
            1,
            1,
            view.CreatureNameColor,
            0,
            $"{view.Character.Identity.Name}'s");
        screen.Write(
            Math.Min(
                38,
                view.Character.Identity.Name.Length + 4),
            1,
            MenuColor,
            0,
            "ITEMS");
        screen.Write(
            1,
            3,
            15,
            0,
            "READY ITEM");
        for (var index = 0; drawRows && index < view.ItemRows.Count; index++)
        {
            var active = index == view.ItemSelection;
            screen.Write(
                1,
                5 + index,
                active ? (byte)0 : MenuColor,
                active ? HighlightColor : (byte)0,
                Truncate(view.ItemRows[index], 38));
        }
        if (drawActions)
        {
            DrawHorizontalOptions(
                screen,
                view.ItemActionOptions,
                view.ItemActionSelection);
        }
    }

    private void DrawItemConfirmation(
        MonoGameTextScreen screen,
        CharacterViewSession view) =>
        DrawItemConfirmation(
            screen,
            view,
            itemConfirmationText);

    private static void DrawItemConfirmation(
        MonoGameTextScreen screen,
        CharacterViewSession view,
        TextRevealState confirmationText,
        bool promptOnCanvas = false)
    {
        var message = confirmationText.VisibleText;
        if (view.ConfirmsLostScribing)
        {
            DrawPendingScribeWarning(screen, view, message);
        }
        else
        {
            DrawConfirmationMessage(screen, message);
        }
        if (confirmationText.Complete && !promptOnCanvas)
        {
            screen.Write(
                0,
                24,
                QueryColor,
                0,
                view.ConfirmationPrompt);
            DrawHorizontalOptions(
                screen,
                view.Options,
                view.Selection,
                view.ConfirmationPrompt.Length);
        }
    }

    /// <summary>
    /// viewchar.pas:CheckItemAvail, lines 400-404: DisplayCreatureName at
    /// column 1, row 21 (charhlp.pas:1004-1018, see
    /// CharacterViewSession.CreatureNameColor), then the warning in yellow through
    /// DisplayMessageWindow(1, 21, 38, 22) from column Length(name) + 2,
    /// leading space and all, wrapping as the source does.
    /// </summary>
    private static void DrawPendingScribeWarning(
        MonoGameTextScreen screen,
        CharacterViewSession view,
        string visible)
    {
        var name = view.Character.Identity.Name;
        screen.Write(
            1,
            21,
            view.CreatureNameColor,
            0,
            visible[..Math.Min(name.Length, visible.Length)]);
        if (visible.Length <= name.Length)
        {
            return;
        }
        var cursor = new TextWindowCursor
        {
            Column = name.Length + 2,
            Row = 21,
        };
        foreach (var run in TextWindowFlow.Flow(
                     visible[name.Length..],
                     1,
                     21,
                     38,
                     22,
                     clearFirst: false,
                     cursor))
        {
            screen.Write(run.Column, run.Row, 14, 0, run.Text);
        }
    }

    private static void DrawConfirmationMessage(
        MonoGameTextScreen screen,
        string message)
    {
        var split = message.Length <= 38
            ? message.Length
            : message.LastIndexOf(
                ' ',
                Math.Min(38, message.Length - 1));
        if (split <= 0)
        {
            split = Math.Min(38, message.Length);
        }
        screen.Write(
            1,
            21,
            14,
            0,
            message[..split]);
        if (split < message.Length)
        {
            screen.Write(
                1,
                22,
                14,
                0,
                Truncate(
                    message[(split + 1)..]
                        .TrimStart(),
                    38));
        }
    }

    internal static void DrawHorizontalOptions(
        MonoGameTextScreen screen,
        IReadOnlyList<string> options,
        int selection,
        int startColumn = 0) =>
        MonoGamePresentationHelpers.DrawHorizontalOptions(
            screen,
            options,
            selection,
            startColumn);

    private bool Pressed(
        KeyboardState _,
        Keys key) =>
        input.IsPressed(key);

    private static string Truncate(
        string value,
        int length) =>
        value.Length <= length
            ? value
            : value[..length];

    private void DrawWindowFrame(
        SpriteBatch spriteBatch,
        MonoGameTextScreen screen) =>
        frameRenderer.DrawWindowFrame(
            spriteBatch,
            screen,
            junction0: session.TopJunctions.First,
            junction1: session.TopJunctions.Second,
            junction2: session.TopJunctions.Third);

    private void DrawCharacterSheetFrame(
        SpriteBatch spriteBatch,
        MonoGameTextScreen screen) =>
        frameRenderer.DrawCharacterSheetFrame(
            spriteBatch,
            screen,
            session.TopJunctions.First,
            session.TopJunctions.Second,
            session.TopJunctions.Third);

    private static StartupMenuSession CreateSession(
        string? saveDirectory,
        BaseItemCatalog? baseItems)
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
                    .Identity.Name),
            baseItems);
    }
}
