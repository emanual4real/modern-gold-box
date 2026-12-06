using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Game;
using ChampionsOfKrynn.Formats.Characters;
using ChampionsOfKrynn.Presentation.MainMenu;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using ChampionsOfKrynn.Formats.Presentation;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.MonoGame;

public sealed class MonoGameMainMenu
{
    private const byte QueryColor = 13;
    private const byte MenuColor = 10;
    private const byte HighlightColor = 15;

    private readonly StartupMenuSession session = CreateSession();
    private readonly bool demoAvailable;
    private readonly DaxPicture? borderSymbols;
    private Texture2D? borderAtlas;
    private KeyboardState previousKeyboard;
    private bool playDemoVisible;
    private int playDemoSelection;

    public MonoGameMainMenu(
        bool demoAvailable = false,
        DaxPicture? borderSymbols = null)
    {
        this.demoAvailable = demoAvailable;
        this.borderSymbols = borderSymbols;
    }

    public void Dispose()
    {
        borderAtlas?.Dispose();
        borderAtlas = null;
    }

    private void DrawBorder(
        SpriteBatch spriteBatch,
        MonoGameTextScreen screen)
    {
        if (borderSymbols is null ||
            borderSymbols.Frames.Count < 36)
        {
            DrawFallbackBorder(screen);
            return;
        }

        borderAtlas ??= RenderBorderAtlas(spriteBatch);
        byte[] top =
        [
            0, 0, 0, 0, 0, 0, 0, 10, 0, 0,
            0, 0, 0, 0, 0, 0, 0, 0, 0, 6,
            0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
            14, 0, 0, 0, 0, 0, 0, 0, 0, 0,
        ];
        for (var column = 0; column < 40; column++)
        {
            DrawBorderTile(
                spriteBatch,
                borderAtlas,
                column,
                0,
                top[column]);
            DrawBorderTile(
                spriteBatch,
                borderAtlas,
                column,
                23,
                0);
        }
        for (var row = 1; row < 24; row++)
        {
            DrawBorderTile(
                spriteBatch,
                borderAtlas,
                0,
                row,
                SideTile(row));
            DrawBorderTile(
                spriteBatch,
                borderAtlas,
                39,
                row,
                SideTile(row));
        }
    }

    private static void DrawFallbackBorder(
        MonoGameTextScreen screen)
    {
        var horizontal = "+" + new string('-', 38) + "+";
        screen.Write(0, 0, 15, 0, horizontal);
        for (var row = 1; row < 24; row++)
        {
            screen.Write(0, row, 15, 0, "|");
            screen.Write(39, row, 15, 0, "|");
        }
        screen.Write(0, 24, 15, 0, horizontal);
    }

    private Texture2D RenderBorderAtlas(
        SpriteBatch spriteBatch)
    {
        const int borderSymbolFrame = 20;
        const int frameCount = 15;
        var pixels = new Color[frameCount * 8 * 8];
        for (var frame = 0; frame < frameCount; frame++)
        {
            var source = borderSymbols!.Frames[
                borderSymbolFrame + frame];
            for (var y = 0; y < 8; y++)
            {
                for (var x = 0; x < 8; x++)
                {
                    var color =
                        source[y * 8 + x];
                    pixels[y * frameCount * 8 +
                        frame * 8 + x] =
                        EgaPalette.Color(
                            color == 13
                                ? (byte)0
                                : color);
                }
            }
        }

        var atlas = new Texture2D(
            spriteBatch.GraphicsDevice,
            frameCount * 8,
            8);
        atlas.SetData(pixels);
        return atlas;
    }

    private static int SideTile(int row) =>
        row switch
        {
            0 or 23 => 0,
            1 => 3,
            22 => 5,
            _ => 4,
        };

    private static void DrawBorderTile(
        SpriteBatch spriteBatch,
        Texture2D atlas,
        int column,
        int row,
        int frame)
    {
        spriteBatch.Draw(
            atlas,
            new Rectangle(
                column * 8,
                row * 8,
                8,
                8),
            new Rectangle(frame * 8, 0, 8, 8),
            Color.White);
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

    public void CompletePostCombat(CombatOutcome outcome) =>
        session.GameLoop.CompletePostCombat(outcome);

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
        playDemoSelection = 0;
        previousKeyboard = keyboard ?? default;
    }

    public void Update(KeyboardState keyboard)
    {
        if (playDemoVisible)
        {
            if (Pressed(keyboard, Keys.Left) ||
                Pressed(keyboard, Keys.Up))
            {
                playDemoSelection = 0;
            }
            else if (Pressed(keyboard, Keys.Right) ||
                     Pressed(keyboard, Keys.Down))
            {
                playDemoSelection = 1;
            }
            else if (Pressed(keyboard, Keys.Enter) ||
                     Pressed(keyboard, Keys.Space))
            {
                if (playDemoSelection == 0)
                {
                    playDemoVisible = false;
                }
                else if (demoAvailable)
                {
                    playDemoVisible = false;
                    session.BeginDemo();
                }
            }
            else if (Pressed(keyboard, Keys.Escape))
            {
                Quit();
            }

            previousKeyboard = keyboard;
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

        previousKeyboard = keyboard;
    }

    public void OnTextInput(
        object? sender,
        TextInputEventArgs args)
    {
        session.Type(args.Character);
    }

    public void Draw(
        SpriteBatch spriteBatch,
        MonoGameTextScreen screen)
    {
        screen.Clear();
        DrawBorder(spriteBatch, screen);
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

    public void ReturnFromDemo(
        KeyboardState keyboard)
    {
        session.ReturnFromDemo();
        playDemoSelection = 0;
        playDemoVisible = true;
        previousKeyboard = keyboard;
    }

    public void RecoverFromDemo(
        KeyboardState keyboard,
        Exception exception)
    {
        session.ReturnFromDemo(
            $"DEMO STOPPED: {exception.Message}");
        playDemoSelection = 1;
        playDemoVisible = true;
        previousKeyboard = keyboard;
    }

    private void DrawPlayDemo(MonoGameTextScreen screen)
    {
        const string query = "Champions of Krynn v1.2";
        const int promptRow = 24;
        screen.Write(0, promptRow, 13, 0, query);
        var menuColumn = query.Length;
        var playSelected = playDemoSelection == 0;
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
        KeyboardState keyboard,
        Keys key) =>
        keyboard.IsKeyDown(key) &&
        previousKeyboard.IsKeyUp(key);

    private static string Truncate(
        string value,
        int length) =>
        value.Length <= length
            ? value
            : value[..length];

    private static StartupMenuSession CreateSession()
    {
        var saveDirectory = Path.Combine(
            Environment.CurrentDirectory,
            "saves");
        var creationSaves = new CreatedCharacterSaveService(saveDirectory);
        var partySaves = new PartySaveService(saveDirectory);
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
                    saveDirectory),
                (party, stem) => savedCharacters.AddToParty(
                    party,
                    saveDirectory,
                    stem),
                partySaves.Save,
                () => partyReader.DiscoverModern(saveDirectory),
                slot => partyReader.ReadModern(saveDirectory, slot)));
    }
}
