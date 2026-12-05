using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Presentation.MainMenu;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.MonoGame;

public sealed class MonoGameMainMenu
{
    private readonly StartupMenuSession session =
        new(new SystemRandom());
    private KeyboardState previousKeyboard;

    public bool ExitRequested => session.ExitRequested;

    public void Reset()
    {
        previousKeyboard = default;
    }

    public void Update(KeyboardState keyboard)
    {
        if (session.ConfirmingExit)
        {
            if (Pressed(keyboard, Keys.Y) ||
                Pressed(keyboard, Keys.Enter))
            {
                session.ConfirmExit();
            }
            else if (Pressed(keyboard, Keys.N) ||
                     Pressed(keyboard, Keys.Escape))
            {
                session.CancelExit();
            }
        }
        else if (session.CharacterCreation is { } creation)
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
            if (Pressed(keyboard, Keys.F1))
            {
                session.BeginCharacterCreation();
            }
            if (Pressed(keyboard, Keys.Escape))
            {
                session.ActivateExit();
            }
        }

        previousKeyboard = keyboard;
    }

    public void OnTextInput(
        object? sender,
        TextInputEventArgs args)
    {
        session.CharacterCreation?.Type(args.Character);
    }

    public void Draw(MonoGameTextScreen screen)
    {
        screen.Clear();
        DrawHeader(screen);
        if (session.ConfirmingExit)
        {
            screen.Write(2, 3, 14, 0, "EXIT TO DOS");
            screen.Write(2, 5, 7, 0, "Exit without saving?");
            screen.Write(2, 7, 10, 0, "Y - YES     N - NO");
            return;
        }

        if (session.CharacterCreation is { } creation)
        {
            DrawCharacterCreation(screen, creation);
            return;
        }

        DrawMainMenu(screen);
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
        screen.Write(2, 3, 11, 0, "STARTUP");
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
                active ? (byte)0 : (byte)7,
                active ? (byte)14 : (byte)0,
                $"{index + 1,2} {session.Options[index].Label}");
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
            "UP/DOWN SELECT  ENTER ACTIVATE");
    }

    private static void DrawCharacterCreation(
        MonoGameTextScreen screen,
        CharacterCreationSession creation)
    {
        screen.Write(2, 3, 11, 0, creation.Title.ToUpperInvariant());
        if (creation.Step is
            CharacterCreationStep.Name)
        {
            screen.Write(
                2,
                6,
                7,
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
                    active ? (byte)0 : (byte)7,
                    active ? (byte)14 : (byte)0,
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
}
