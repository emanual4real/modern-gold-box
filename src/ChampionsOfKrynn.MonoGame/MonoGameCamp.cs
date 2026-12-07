using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Formats.Characters;
using ChampionsOfKrynn.Formats.Presentation;
using ChampionsOfKrynn.Presentation.Camp;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Microsoft.Xna.Framework.Graphics;
using ModernGoldBox.Engine;
using ModernGoldBox.Presentation;

namespace ChampionsOfKrynn.MonoGame;

public sealed class MonoGameCamp
{
    private readonly MonoGameFrameRenderer frameRenderer;
    private CampScreenSession? session;
    private readonly InputEdgeTracker<Keys> input = new();

    public bool Started => session is not null;

    public bool ExitRequested =>
        session?.ExitRequested == true;

    public bool RestInterrupted =>
        session?.RestInterrupted == true;

    public MonoGameCamp(DaxPicture? borderSymbols = null)
    {
        frameRenderer = new(borderSymbols);
    }

    public void Start(
        CampSession camp,
        string? saveDirectory = null)
    {
        var directory = string.IsNullOrWhiteSpace(
            saveDirectory)
            ? Path.Combine(
                Environment.CurrentDirectory,
                "saves")
            : Path.GetFullPath(saveDirectory);
        var saves = new PartySaveService(directory);
        session = new(
            camp,
            new SystemRandom(),
            services: new(saves.Save));
        input.Reset([]);
    }

    public void Reset()
    {
        session = null;
        input.Reset([]);
    }

    public void SuppressHeldInput(KeyboardState keyboard)
    {
        input.Reset(keyboard.GetPressedKeys());
    }

    public void Update(KeyboardState keyboard)
    {
        input.Update(keyboard.GetPressedKeys());
        if (session is null)
        {
            return;
        }

        if (session.Mode == CampScreenMode.View)
        {
            if (Pressed(keyboard, Keys.Left))
            {
                session.SelectPrevious();
            }
            if (Pressed(keyboard, Keys.Right))
            {
                session.SelectNext();
            }
            if (Pressed(keyboard, Keys.Enter) ||
                Pressed(keyboard, Keys.Escape))
            {
                session.Cancel();
            }
        }
        else if (session.Mode is
            CampScreenMode.CopyProtection or
            CampScreenMode.RestElapsed)
        {
            if (Pressed(keyboard, Keys.Back))
            {
                session.Backspace();
            }
            if (Pressed(keyboard, Keys.Enter))
            {
                session.Activate();
            }
            if (Pressed(keyboard, Keys.Escape))
            {
                session.Cancel();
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
            if (Pressed(keyboard, Keys.Enter) ||
                Pressed(keyboard, Keys.Space))
            {
                session.Activate();
            }
            if (Pressed(keyboard, Keys.Escape))
            {
                session.Cancel();
            }
        }

    }

    public void OnTextInput(
        object? sender,
        TextInputEventArgs args)
    {
        session?.Type(args.Character);
    }

    public void Draw(
        SpriteBatch spriteBatch,
        MonoGameTextScreen screen)
    {
        if (session is null)
        {
            return;
        }

        screen.Clear();
        frameRenderer.DrawWindowFrame(spriteBatch, screen);
        screen.Write(2, 1, 14, 0, "CAMP");
        screen.Write(
            2,
            3,
            13,
            0,
            $"PARTY {string.Join(", ", session.Session.Party.Members.Select(
                member => member.Identity.Name))}");

        if (session.Mode == CampScreenMode.View &&
            session.Session.Party.Current is { } character)
        {
            DrawCharacter(screen, character);
        }

        else if (session.Mode ==
            CampScreenMode.CopyProtection &&
            session.CopyProtectionQuestion is { } question)
        {
            screen.Write(
                2,
                6,
                13,
                0,
                $"WHAT IS WORD #{question.WordNumber}");
            screen.Write(
                2,
                8,
                10,
                0,
                $"OF JOURNAL ENTRY #{question.EntryNumber}");
            screen.Write(
                2,
                9,
                10,
                0,
                $"(JOURNAL, PAGE {question.PageNumber})?");
            screen.Write(
                2,
                11,
                7,
                0,
                $"> {session.TextInput}");
        }
        else if (session.Mode ==
            CampScreenMode.RestElapsed)
        {
            screen.Write(
                2,
                7,
                13,
                0,
                "MINUTES COMPLETED");
            screen.Write(
                2,
                9,
                7,
                0,
                $"> {session.TextInput}");
        }
        else
        {
            DrawOptions(screen);
        }

        screen.Write(
            2,
            22,
            10,
            0,
            Truncate(session.Status, 36));
        screen.Write(
            2,
            24,
            8,
            0,
            session.Mode switch
            {
                CampScreenMode.View =>
                    "LEFT/RIGHT PARTY  ENTER RETURN",
                CampScreenMode.CastTarget =>
                    "UP/DOWN TARGET  ENTER CAST",
                CampScreenMode.CastCombatOnly =>
                    "UP/DOWN SELECT  ENTER CONFIRM",
                CampScreenMode.CastFireShield =>
                    "UP/DOWN FLAME  ENTER CAST",
                CampScreenMode.CopyProtection =>
                    "TYPE ANSWER  ENTER SUBMIT  ESC CANCEL",
                CampScreenMode.SaveSlot =>
                    "UP/DOWN SLOT  ENTER SAVE",
                CampScreenMode.ConfirmSaveOverwrite =>
                    "UP/DOWN SELECT  ENTER CONFIRM",
                CampScreenMode.RestInterruption =>
                    "UP/DOWN SELECT  ENTER CONFIRM",
                CampScreenMode.RestElapsed =>
                    "TYPE MINUTES  ENTER CONTINUE  ESC CANCEL",
                _ => "UP/DOWN SELECT  ENTER ACTIVATE",
            });
    }

    public void Dispose() =>
        frameRenderer.Dispose();

    private void DrawOptions(MonoGameTextScreen screen)
    {
        for (var index = 0;
             index < session!.Options.Count;
             index++)
        {
            var active = index == session.Selection;
            screen.Write(
                3,
                5 + index,
                active ? (byte)0 : (byte)10,
                active ? (byte)15 : (byte)0,
                $"{index + 1,2} {session.Options[index]}");
        }
    }

    private static void DrawCharacter(
        MonoGameTextScreen screen,
        Character character)
    {
        screen.Write(
            2,
            5,
            14,
            0,
            character.Identity.Name);
        screen.Write(
            2,
            7,
            10,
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
}
