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
using ModernGoldBox.Engine;
using ModernGoldBox.Presentation;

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
    private readonly PlayDemoPromptSession prompt = new(30);
    private readonly ScreenPointerMapper pointerMapper = new();
    private readonly InputEdgeTracker<bool> pointer = new();
    private readonly InputEdgeTracker<Keys> input = new();
    private readonly TextRevealState itemConfirmationText =
        new(60);
    private readonly MonoGameStatusToast menuToast = new();
    private readonly MonoGameCombatSpriteResources? spriteResources;
    private readonly BaseItemCatalog? baseItems;
    private readonly Dictionary<string, Texture2D> appearanceTextures = [];
    private GraphicsDevice? graphics;
    private bool playDemoVisible;
    private bool preservePromptTimeout;

    public MonoGameMainMenu(
        bool demoAvailable = false,
        DaxPicture? borderSymbols = null,
        string? saveDirectory = null,
        BaseItemCatalog? baseItems = null,
        MonoGameCombatSpriteResources? spriteResources = null)
    {
        this.demoAvailable = demoAvailable;
        frameRenderer = new(borderSymbols);
        this.spriteResources = spriteResources;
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
        foreach (var texture in appearanceTextures.Values)
        {
            texture.Dispose();
        }
        appearanceTextures.Clear();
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
            Mouse.GetState().LeftButton == ButtonState.Pressed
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
        playDemoVisible = true;
        if (preservePromptTimeout)
        {
            preservePromptTimeout = false;
        }
        else
        {
            prompt.Reset(30);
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
        if (playDemoVisible)
        {
            var pointerColumn = 0;
            var pointerRow = 0;
            var pointerMapped = pointerMapper.TryMap(
                mouse.X,
                mouse.Y,
                viewportX,
                viewportY,
                viewportWidth,
                viewportHeight,
                out pointerColumn,
                out pointerRow);
            if (pointer.IsPressed(true) &&
                pointerMapped &&
                pointerRow == 24 &&
                prompt.TrySelectAt(
                    pointerColumn -
                    PlayDemoQuery.Length))
            {
                if (prompt.Selection == 0)
                {
                    playDemoVisible = false;
                }
                else
                {
                    TryBeginDemo();
                }
            }
            else if (Pressed(keyboard, Keys.P))
            {
                prompt.TrySelect('P');
                playDemoVisible = false;
            }
            else if (Pressed(keyboard, Keys.D))
            {
                prompt.TrySelect('D');
                TryBeginDemo();
            }
            else if (Pressed(keyboard, Keys.Left) ||
                     Pressed(keyboard, Keys.Up))
            {
                prompt.Select(0);
            }
            else if (Pressed(keyboard, Keys.Right) ||
                     Pressed(keyboard, Keys.Down))
            {
                prompt.Select(1);
            }
            else if (Pressed(keyboard, Keys.Enter) ||
                     Pressed(keyboard, Keys.Space))
            {
                if (prompt.Selection == 0)
                {
                    playDemoVisible = false;
                }
                else
                {
                    TryBeginDemo();
                }
            }
            else if (prompt.Advance(
                         gameTime.ElapsedGameTime.TotalSeconds))
            {
                prompt.Select(1);
                TryBeginDemo();
            }
            else if (Pressed(keyboard, Keys.Escape))
            {
                Quit();
            }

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
                if (Pressed(keyboard, Keys.Enter) ||
                    Pressed(keyboard, Keys.Space) &&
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
            DrawPlayDemo(screen);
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
        prompt.Reset(10);
        prompt.Select(1);
        preservePromptTimeout = true;
        playDemoVisible = true;
        input.Reset(keyboard.GetPressedKeys());
        pointer.Reset([]);
    }

    public void RecoverFromDemo(
        KeyboardState keyboard,
        Exception exception)
    {
        session.ReturnFromDemo(
            $"DEMO STOPPED: {exception.Message}");
        prompt.Reset(10);
        prompt.Select(1);
        playDemoVisible = true;
        input.Reset(keyboard.GetPressedKeys());
        pointer.Reset([]);
    }

    private void DrawPlayDemo(MonoGameTextScreen screen)
    {
        const int promptRow = 24;
        screen.Write(
            0,
            promptRow,
            13,
            0,
            PlayDemoQuery);
        var menuColumn = PlayDemoQuery.Length;
        var playSelected = prompt.Selection == 0;
        if (playSelected)
        {
            screen.Write(
                menuColumn,
                promptRow,
                0,
                15,
                "Play");
        }
        else
        {
            screen.Write(
                menuColumn,
                promptRow,
                15,
                0,
                "P");
            screen.Write(
                menuColumn + 1,
                promptRow,
                10,
                0,
                "lay");
        }
        screen.Write(
            menuColumn + 4,
            promptRow,
            10,
            0,
            " ");
        if (playSelected)
        {
            screen.Write(
                menuColumn + 5,
                promptRow,
                15,
                0,
                "D");
            screen.Write(
                menuColumn + 6,
                promptRow,
                10,
                0,
                "emo");
        }
        else
        {
            screen.Write(
                menuColumn + 5,
                promptRow,
                0,
                15,
                "Demo");
        }
        if (!demoAvailable)
        {
            screen.Write(2, 12, 4, 0, "DEMO RESOURCES NOT LOADED");
        }
        else if (session.Status.StartsWith(
                     "DEMO STOPPED:",
                     StringComparison.Ordinal))
        {
            screen.Write(
                2,
                13,
                4,
                0,
                Truncate(session.Status, 36));
        }
    }

    private void DrawMainMenu(MonoGameTextScreen screen)
    {
        if (session.Party.Members.Count > 0)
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
            11,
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
        CharacterViewSession view) =>
        DrawCharacterView(
            spriteBatch,
            screen,
            view,
            frameRenderer,
            session.Party,
            itemConfirmationText,
            baseItems,
            session.TopJunctions);

    internal static void DrawCharacterView(
        SpriteBatch spriteBatch,
        MonoGameTextScreen screen,
        CharacterViewSession view,
        MonoGameFrameRenderer frameRenderer,
        Party party,
        TextRevealState confirmationText,
        BaseItemCatalog? baseItems = null,
        (int First, int Second, int Third) topJunctions =
            default)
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
            CharacterViewMode.MoneyTarget)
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
                    : view.CurrentMoneyTarget,
                baseItems: baseItems);
            var query = view.Mode == CharacterViewMode.ItemTarget
                ? "Trade with Whom? "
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
            DrawSpellMenu(screen, view, spellMenu, spellCommands);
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
                    confirmationText);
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
        screen.Write(8, 6, 15, 0, "old");
        screen.Write(
            3,
            10,
            15,
            0,
            "ready   action");
        screen.Write(8, 12, 15, 0, "new");
        screen.Write(
            3,
            16,
            15,
            0,
            "ready   action");
        DrawAppearanceSprite(
            spriteBatch,
            24,
            48,
            appearance.OriginalHead,
            appearance.OriginalBody,
            appearance.OriginalColors,
            appearance.OriginalSize,
            0);
        DrawAppearanceSprite(
            spriteBatch,
            96,
            48,
            appearance.OriginalHead,
            appearance.OriginalBody,
            appearance.OriginalColors,
            appearance.OriginalSize,
            1);
        DrawAppearanceSprite(
            spriteBatch,
            24,
            96,
            appearance.Character.Appearance.IconHead,
            appearance.Character.Appearance.IconBody,
            appearance.Character.Appearance.IconColors,
            appearance.Character.Appearance.IconSize,
            0);
        DrawAppearanceSprite(
            spriteBatch,
            96,
            96,
            appearance.Character.Appearance.IconHead,
            appearance.Character.Appearance.IconBody,
            appearance.Character.Appearance.IconColors,
            appearance.Character.Appearance.IconSize,
            1);
        if (appearance.Mode ==
            CharacterAppearanceMode.Confirmation)
        {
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

    private void DrawAppearanceSprite(
        SpriteBatch spriteBatch,
        int x,
        int y,
        byte head,
        byte body,
        IReadOnlyList<byte> colors,
        byte size,
        int frame)
    {
        DrawAppearanceCursor(spriteBatch, x, y);
        if (spriteResources?.HeadLoader is null ||
            spriteResources.BodyLoader is null ||
            graphics is null)
        {
            return;
        }
        var actionOffset = frame == 0 ? 0 : 128;
        var sizeOffset = size == 2 ? 64 : 0;
        var entryOffset = checked(actionOffset + sizeOffset);
        var key =
            $"{head}:{body}:{size}:{string.Join(',', colors)}:{frame}";
        if (!appearanceTextures.TryGetValue(key, out var texture))
        {
            try
            {
                var composed = CombatSpriteCompositor
                    .ComposeWithOpacity(
                        spriteResources.BodyLoader(
                            checked((byte)(body + entryOffset))),
                        spriteResources.HeadLoader(
                            checked((byte)(head + entryOffset))),
                        colors,
                        0);
                var bodyPicture =
                    spriteResources.BodyLoader(
                        checked((byte)(body + entryOffset)));
                var pixels = new Color[composed.Pixels.Length];
                for (var index = 0;
                     index < composed.Pixels.Length;
                     index++)
                {
                    pixels[index] = composed.Opacity[index]
                        ? EgaPalette.Color(
                            composed.Pixels[index])
                        : Color.Transparent;
                }
                texture = new(
                    graphics,
                    bodyPicture.PixelWidth,
                    bodyPicture.Height);
                texture.SetData(pixels);
                appearanceTextures[key] = texture;
            }
            catch (Exception exception) when (
                exception is KeyNotFoundException or
                    InvalidDataException or
                    EndOfStreamException or
                    FormatException or
                    OverflowException)
            {
                return;
            }
        }
        spriteBatch.Draw(
            texture,
            new Rectangle(
                x,
                y,
                texture.Width,
                texture.Height),
            Color.White);
    }

    private void DrawAppearanceCursor(
        SpriteBatch spriteBatch,
        int x,
        int y)
    {
        if (spriteResources?.GenericLoader is null ||
            graphics is null)
        {
            return;
        }
        const string key = "cursor:25";
        if (!appearanceTextures.TryGetValue(key, out var texture))
        {
            try
            {
                var cursor =
                    spriteResources.GenericLoader(25);
                var source = cursor.Frames[0];
                var pixels = source
                    .Select(color => color == 0
                        ? Color.Transparent
                        : EgaPalette.Color(color))
                    .ToArray();
                texture = new(
                    graphics,
                    cursor.PixelWidth,
                    cursor.Height);
                texture.SetData(pixels);
                appearanceTextures[key] = texture;
            }
            catch (Exception exception) when (
                exception is KeyNotFoundException or
                    InvalidDataException or
                    EndOfStreamException or
                    FormatException or
                    OverflowException)
            {
                return;
            }
        }
        spriteBatch.Draw(
            texture,
            new Rectangle(x, y, texture.Width, texture.Height),
            Color.White);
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
            11,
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
    /// viewchar.pas:SpellMenu (lines 1145-1147): the possessive name
    /// (charhlp.pas:DisplayCreatureName) and "Spells in Memory" on row 1,
    /// the list in MenuVertical's window (columns 1-38, rows 5-22) with
    /// labels in the query color, and its command row on row 24.
    /// </summary>
    private static void DrawSpellMenu(
        MonoGameTextScreen screen,
        CharacterViewSession view,
        LabeledVerticalMenu menu,
        HorizontalMenuSession commands)
    {
        const int left = 1;
        const int top = 5;
        const int width = 38;
        var name = view.Character.Identity.Name;
        // DisplayCreatureName: light red out of play, else light cyan
        // (yellow is for enemies in combat, never a party sheet).
        var nameColor = view.Character.InPlay ? (byte)11 : (byte)12;
        screen.Write(1, 1, nameColor, 0, Truncate(name, 34));
        screen.Write(1 + name.Length, 1, nameColor, 0, "'s");
        if (name.Length + 4 < 40)
        {
            screen.Write(
                name.Length + 4,
                1,
                MenuColor,
                0,
                Truncate(view.Title, 40 - name.Length - 4));
        }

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

        var commandText = commands.Text;
        for (var column = 0;
             column < Math.Min(commandText.Length, 40);
             column++)
        {
            var (foreground, background) =
                commands.ColorAt(column, MenuColor, HighlightColor);
            screen.Write(
                column,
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
        bool drawActions = true)
    {
        screen.Write(
            1,
            1,
            11,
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
        for (var index = 0; index < view.ItemRows.Count; index++)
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
        TextRevealState confirmationText)
    {
        var message = confirmationText.VisibleText;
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
        if (confirmationText.Complete)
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
