using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Presentation.Camp;
using Microsoft.Xna.Framework.Input;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.MonoGame;

public sealed class MonoGameCamp
{
    private CampScreenSession? session;
    private KeyboardState previousKeyboard;

    public bool Started => session is not null;

    public bool ExitRequested =>
        session?.ExitRequested == true;

    public void Start(CampSession camp)
    {
        session = new(
            camp,
            new SystemRandom());
        previousKeyboard = default;
    }

    public void Reset()
    {
        session = null;
        previousKeyboard = default;
    }

    public void Update(KeyboardState keyboard)
    {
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

        previousKeyboard = keyboard;
    }

    public void Draw(MonoGameTextScreen screen)
    {
        if (session is null)
        {
            return;
        }

        screen.Clear();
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
            session.Mode == CampScreenMode.View
                ? "LEFT/RIGHT PARTY  ENTER RETURN"
                : "UP/DOWN SELECT  ENTER ACTIVATE");
    }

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
