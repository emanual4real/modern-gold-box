using Microsoft.Xna.Framework.Input;

namespace ChampionsOfKrynn.MonoGame;

public sealed class MonoGameMainMenu
{
    private static readonly Page[] Pages =
    [
        new(
            "STARTUP",
            "Create New Character",
            "Add Character to Party",
            "Load Saved Game",
            "Initialize Mouse/Joystick",
            "Exit to DOS"),
        new(
            "PARTY",
            "Create New Character",
            "Drop Character",
            "Modify Character",
            "View Character",
            "Add Character to Party",
            "Remove Character from Party",
            "Save Current Game",
            "Begin Adventuring",
            "Exit to DOS"),
        new(
            "TRAINING",
            "Create New Character",
            "Drop Character",
            "Modify Character",
            "Train Character",
            "Knight Change Classes",
            "View Character",
            "Add Character to Party",
            "Remove Character from Party",
            "Save Current Game",
            "Begin Adventuring",
            "Exit to DOS"),
        new(
            "CAMP",
            "Save",
            "View",
            "Magic",
            "Rest",
            "Alter",
            "Fix",
            "Exit"),
        new(
            "COMBAT",
            "Move",
            "View",
            "Aim",
            "Use",
            "Cast",
            "Turn",
            "Yell",
            "Done"),
        new(
            "SHOP",
            "Buy",
            "View",
            "Take",
            "Pool",
            "Share",
            "Appraise",
            "Exit"),
        new(
            "TEMPLE",
            "Heal",
            "View",
            "Take",
            "Pool",
            "Share",
            "Appraise",
            "Exit"),
        new(
            "CAMP MAGIC",
            "Cast",
            "Memorize",
            "Scribe",
            "Display",
            "Rest",
            "Exit"),
    ];

    private int pageIndex;
    private int selection;
    private string status = "F1-F8 SWITCH MENUS  UP/DOWN SELECT  ENTER ACTIVATE";
    private KeyboardState previousKeyboard;

    public bool ExitRequested { get; private set; }

    public void Reset()
    {
        pageIndex = 0;
        selection = 0;
        ExitRequested = false;
        status = "F1-F8 SWITCH MENUS  UP/DOWN SELECT  ENTER ACTIVATE";
    }

    public void Update(KeyboardState keyboard)
    {
        var pageKeys = new[]
        {
            Keys.F1,
            Keys.F2,
            Keys.F3,
            Keys.F4,
            Keys.F5,
            Keys.F6,
            Keys.F7,
            Keys.F8,
        };
        for (var index = 0; index < pageKeys.Length; index++)
        {
            if (Pressed(keyboard, pageKeys[index]))
            {
                pageIndex = index;
                selection = 0;
                status =
                    $"SOURCE MENU: {Pages[pageIndex].Title}";
            }
        }

        if (Pressed(keyboard, Keys.Up))
        {
            selection =
                (selection - 1 + Current.Options.Count) %
                Current.Options.Count;
        }
        if (Pressed(keyboard, Keys.Down))
        {
            selection =
                (selection + 1) % Current.Options.Count;
        }
        if (Pressed(keyboard, Keys.Enter) ||
            Pressed(keyboard, Keys.Space))
        {
            status =
                $"{Current.Title}: {Current.Options[selection]} (ADAPTER DEFERRED)";
        }
        if (Pressed(keyboard, Keys.Escape))
        {
            ExitRequested = true;
        }

        previousKeyboard = keyboard;
    }

    public void Draw(MonoGameTextScreen screen)
    {
        screen.Clear();
        screen.Write(
            2,
            1,
            14,
            0,
            "CHAMPIONS OF KRYNN");
        screen.Write(
            2,
            3,
            11,
            0,
            Current.Title);
        for (var index = 0; index < Current.Options.Count; index++)
        {
            var active = index == selection;
            screen.Write(
                3,
                5 + index,
                active ? (byte)0 : (byte)7,
                active ? (byte)14 : (byte)0,
                $"{index + 1,2} {Current.Options[index]}");
        }
        screen.Write(
            2,
            22,
            10,
            0,
            Truncate(status, 36));
        screen.Write(
            2,
            24,
            8,
            0,
            "ESC EXIT");
    }

    private Page Current => Pages[pageIndex];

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

    private sealed class Page
    {
        public Page(
            string title,
            params string[] options)
        {
            Title = title;
            Options = options;
        }

        public string Title { get; }

        public IReadOnlyList<string> Options { get; }
    }
}
