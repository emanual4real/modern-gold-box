using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Game;
using ChampionsOfKrynn.Formats.Characters;
using ChampionsOfKrynn.Formats.Presentation;
using ChampionsOfKrynn.Presentation.MainMenu;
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
    private bool playDemoVisible;
    private bool preservePromptTimeout;

    public MonoGameMainMenu(
        bool demoAvailable = false,
        DaxPicture? borderSymbols = null,
        string? saveDirectory = null)
    {
        this.demoAvailable = demoAvailable;
        frameRenderer = new(borderSymbols);
        session = CreateSession(saveDirectory);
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

        if (session.CharacterCreation is { } creation)
        {
            if (Pressed(keyboard, Keys.Escape))
            {
                session.CancelCharacterCreation();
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
                if (Pressed(keyboard, Keys.Up))
                {
                    creation.MoveSelection(-1);
                }
                if (Pressed(keyboard, Keys.Down))
                {
                    creation.MoveSelection(1);
                }
                if (Pressed(
                        keyboard,
                        Keys.R) &&
                    creation.Step == CharacterCreationStep.Confirm)
                {
                    creation.Reroll();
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
                if (Pressed(keyboard, Keys.Up))
                {
                    session.MoveSelection(-1);
                }
                if (Pressed(keyboard, Keys.Down))
                {
                    session.MoveSelection(1);
                }
                if (session.Mode == StartupMenuMode.ModifyCharacter)
                {
                    if (Pressed(keyboard, Keys.Left))
                    {
                        session.AdjustModification(false);
                    }
                    if (Pressed(keyboard, Keys.Right))
                    {
                        session.AdjustModification(true);
                    }
                }
                if (Pressed(keyboard, Keys.Enter) ||
                    Pressed(keyboard, Keys.Space))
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
            menuPointerColumn is >= 2 and <= 38 &&
            session.Mode == StartupMenuMode.MainMenu)
        {
            var optionIndex = menuPointerRow - 6;
            if (optionIndex >= 0 &&
                optionIndex < session.Options.Count)
            {
                session.MoveSelection(
                    optionIndex - session.Selection);
                session.Activate();
            }
        }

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
        if (!playDemoVisible)
        {
            frameRenderer.DrawWindowFrame(
                spriteBatch,
                screen);
        }
        if (playDemoVisible)
        {
            DrawPlayDemo(screen);
            return;
        }

        DrawHeader(screen);
        if (session.CharacterCreation is { } creation)
        {
            DrawCharacterCreation(screen, creation);
            return;
        }

        if (session.Mode == StartupMenuMode.MainMenu)
        {
            DrawMainMenu(screen);
        }
        else if (session.Mode == StartupMenuMode.ViewCharacter &&
                 session.SelectedCharacter is { } character)
        {
            screen.Write(
                2,
                3,
                11,
                0,
                "VIEW CHARACTER");
            DrawCharacterSummary(screen, character);
            screen.Write(
                2,
                22,
                8,
                0,
                "ENTER OR ESC RETURN");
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

    private void DrawHeader(MonoGameTextScreen screen)
    {
        screen.Write(
            2,
            1,
            14,
            0,
            "CHAMPIONS OF KRYNN");
    }

    private void DrawMainMenu(MonoGameTextScreen screen)
    {
        screen.Write(2, 3, QueryColor, 0, "STARTUP");
        if (session.Party.Members.Count > 0)
        {
            screen.Write(
                2,
                4,
                8,
                0,
                Truncate(
                    "PARTY " +
                    string.Join(
                        ", ",
                        session.Party.Members.Select(
                            member => member.Identity.Name)),
                    36));
        }

        for (var index = 0;
             index < session.Options.Count;
             index++)
        {
            var active = index == session.Selection;
            screen.Write(
                3,
                6 + index,
                active ? (byte)0 : MenuColor,
                active ? HighlightColor : (byte)0,
                $"{index + 1,2} {session.Options[index].Label}");
        }

        screen.Write(
            2,
            22,
            MenuColor,
            0,
            Truncate(session.Status, 36));
        screen.Write(
            2,
            24,
            8,
            0,
            "UP/DOWN SELECT  ENTER ACTIVATE");
    }

    private void DrawDialog(MonoGameTextScreen screen)
    {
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

        if (session.Status.Length > 0)
        {
            screen.Write(
                2,
                24,
                MenuColor,
                0,
                Truncate(session.Status, 36));
        }
    }

    private static void DrawCharacterCreation(
        MonoGameTextScreen screen,
        CharacterCreationSession creation)
    {
        screen.Write(
            2,
            3,
            QueryColor,
            0,
            creation.Title.ToUpperInvariant());
        if (creation.Step is
            CharacterCreationStep.Name)
        {
            screen.Write(
                2,
                6,
                MenuColor,
                0,
                Truncate(creation.Name + "_", 36));
            screen.Write(
                2,
                8,
                8,
                0,
                "1-15 CHARACTERS  ENTER CONTINUE");
        }
        else if (creation.Step is
                 CharacterCreationStep.Confirm &&
                 creation.Candidate is { } character)
        {
            DrawCharacterSummary(screen, character);
            screen.Write(
                2,
                20,
                10,
                0,
                "ENTER ADD TO PARTY  R REROLL");
        }
        else
        {
            for (var index = 0;
                 index < creation.Options.Count;
                 index++)
            {
                var active = index == creation.Selection;
                screen.Write(
                    3,
                    5 + index,
                    active ? (byte)0 : MenuColor,
                    active ? HighlightColor : (byte)0,
                    $"{index + 1,2} {creation.Options[index]}");
            }
        }

        if (creation.Status.Length > 0)
        {
            screen.Write(
                2,
                22,
                12,
                0,
                Truncate(creation.Status, 36));
        }
        screen.Write(
            2,
            24,
            8,
            0,
            "ESC CANCEL");
    }

    private static void DrawCharacterSummary(
        MonoGameTextScreen screen,
        Character character)
    {
        screen.Write(
            2,
            5,
            14,
            0,
            Truncate(character.Identity.Name, 36));
        screen.Write(
            2,
            7,
            7,
            0,
            $"{character.Identity.Race} {character.Identity.CharacterClass}");
        var row = 9;
        foreach (var ability in Enum.GetValues<Ability>())
        {
            screen.Write(
                2,
                row++,
                7,
                0,
                $"{ability,-12} {character.Abilities[ability].Current,2}");
        }
        screen.Write(
            2,
            row,
            7,
            0,
            $"HP {character.CurrentHitPoints}/{character.MaximumHitPoints}");
    }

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

    private static StartupMenuSession CreateSession(
        string? saveDirectory)
    {
        var directory = string.IsNullOrWhiteSpace(
            saveDirectory)
            ? Path.Combine(
                Environment.CurrentDirectory,
                "saves")
            : Path.GetFullPath(saveDirectory);
        var creationSaves = new CreatedCharacterSaveService(directory);
        var partySaves = new PartySaveService(directory);
        var partyReader = new PartySaveReader();
        var savedCharacters = new SavedCharacterAdditionService(
            new CharacterSaveReader(),
            new CharacterDerivedStatCalculator());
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
                slot => partyReader.Read(directory, slot)));
    }
}
