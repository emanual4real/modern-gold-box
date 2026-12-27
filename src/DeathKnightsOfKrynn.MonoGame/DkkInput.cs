using DeathKnightsOfKrynn.Core.Input;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using ModernGoldBox.Presentation;

namespace DeathKnightsOfKrynn.MonoGame;

/// <summary>One input of the game: a key as ReadGameKey gives it, or a mouse click at a character cell.</summary>
public readonly record struct GameInput(char Key, bool Extended, int? ClickColumn = null, int? ClickRow = null)
{
    public bool IsClick => ClickColumn is not null;
}

/// <summary>
/// The keyboard and mouse of the window as the original's input: gameio.pas:ReadGameKey and its Ctrl keys, and TranslateMouse (the
/// left button is Enter with a click, the right button Escape). The window supplies the states each update; the typed characters come from the window's text input.
/// </summary>
// PORT DEFECT: no joystick (user decision 2026-12-22, D7): gameio.pas:TranslateJoystick and joystick.pas are not used; the keyboard and the
// mouse are the only inputs.
public sealed class DkkInput(GameKeyState keyState)
{
    private readonly InputEdgeTracker<Keys> keys = new();
    private readonly ScreenPointerMapper mapper = new();
    private readonly Queue<char> typed = new();
    private ButtonState previousLeft;
    private ButtonState previousRight;

    public GameKeyState State => keyState;

    /// <summary>The last click this input produced, for the mouse debug title.</summary>
    public string LastClick { get; set; } = "none";
    private int clickCount;

    /// <summary>What the last fresh press turned into, for the mouse debug title.</summary>
    public string ClickTrace { get; private set; } = "no press";


    /// <summary>A character typed in the window (the window's text input).</summary>
    public void Type(char character)
    {
        if (character is >= ' ' and < (char)127)
        {
            typed.Enqueue(character);
        }
    }

    /// <summary>Forgets what is typed and takes the keys and buttons held now as already seen, after something else had them.</summary>
    public void Reset(KeyboardState keyboard, MouseState mouse)
    {
        keys.Reset(keyboard.GetPressedKeys());
        typed.Clear();
        previousLeft = mouse.LeftButton;
        previousRight = mouse.RightButton;
    }

    /// <summary>The keys of this update in the order the original's loop would see them.</summary>
    public IEnumerable<GameInput> Poll(
        KeyboardState keyboard,
        MouseState mouse,
        (int X, int Y, int Width, int Height) frame)
    {
        keys.Update(keyboard.GetPressedKeys());
        var control = keyboard.IsKeyDown(Keys.LeftControl) || keyboard.IsKeyDown(Keys.RightControl);
        foreach (var (key, code) in Extended)
        {
            if (keys.IsPressed(key))
            {
                yield return new GameInput((char)code, true);
            }
        }
        if ((keys.IsPressed(Keys.Q) || keys.IsPressed(Keys.A)) && (keyboard.IsKeyDown(Keys.LeftAlt) || keyboard.IsKeyDown(Keys.RightAlt)))
        {
            // c_keys.pas: Alt-Q and Alt-A are extended scan codes 16 and 30, which combat.pas:352 takes to give every character to the computer.
            yield return new GameInput((char)(keys.IsPressed(Keys.Q) ? 16 : 30), true);
        }
        if (keys.IsPressed(Keys.X) && (keyboard.IsKeyDown(Keys.LeftAlt) || keyboard.IsKeyDown(Keys.RightAlt)))
        {
            // c_keys.pas: Alt-X is extended scan code 45, the victory cheat (combat.pas:358); the control gates it by developer mode.
            yield return new GameInput((char)45, true);
        }
        if (keys.IsPressed(Keys.M) && (keyboard.IsKeyDown(Keys.LeftAlt) || keyboard.IsKeyDown(Keys.RightAlt)))
        {
            // c_keys.pas: Alt-M is extended scan code 50, quick-fight magic on or off (combat.pas:346-350, combatai.pas:510-514).
            yield return new GameInput((char)50, true);
        }
        if (!keyboard.NumLock)
        {
            // gameio.pas:ReadGameKey: the number pad with Num Lock off sends the extended codes of the arrows, Home, End, Page Up and Page Down
            // (the diagonals 7, 9, 1 and 3). With Num Lock on it sends the digits, which the menus take as the same directions.
            foreach (var (key, code) in NumberPad)
            {
                if (keys.IsPressed(key))
                {
                    yield return new GameInput((char)code, true);
                }
            }
        }
        if (keys.IsPressed(Keys.Enter))
        {
            yield return new GameInput('\r', false);
        }
        if (keys.IsPressed(Keys.Escape))
        {
            yield return new GameInput('\u001b', false);
        }
        if (keys.IsPressed(Keys.Back))
        {
            yield return new GameInput('\b', false);
        }
        if (control)
        {
            // gameio.pas:ReadGameKey's control keys: Ctrl-S, Ctrl-U, Ctrl-D and Ctrl-C.
            foreach (var (key, code) in ControlKeys)
            {
                if (keys.IsPressed(key))
                {
                    GameKeyRules.Apply(code, keyState);
                }
            }
            typed.Clear();
        }
        while (typed.Count > 0)
        {
            yield return new GameInput(typed.Dequeue(), false);
        }

        // gameio.pas:TranslateMouse.
        var left = mouse.LeftButton;
        var right = mouse.RightButton;
        var special = left == ButtonState.Pressed && previousLeft == ButtonState.Released ? 1
            : right == ButtonState.Pressed && previousRight == ButtonState.Released ? 2
            : 0;
        previousLeft = left;
        previousRight = right;
        // gameio.pas:122-123: ReadGameKey reads the mouse only while GDVars.mousePresent is set; Initialize Mouse/Joystick can turn it off.
        if (!keyState.MousePresent)
        {
            yield break;
        }
        if (special != 0 && frame.Width > 0 && frame.Height > 0)
        {
            var (click, key) = GameKeyRules.TranslateMouse(special);
            keyState.MouseClick = click;
            var keyText = key is null ? "null" : ((int)key.Value).ToString();
            var mapped = mapper.TryMap(mouse.X, mouse.Y, frame.X, frame.Y, frame.Width, frame.Height, out var c0, out var r0);
            ClickTrace = $"special={special} key={keyText} map={mapped} cell={c0},{r0}";
            if (key == GameKeyRules.Enter
                && mapper.TryMap(mouse.X, mouse.Y, frame.X, frame.Y, frame.Width, frame.Height, out var column, out var row))
            {
                clickCount++;
                LastClick = $"click#{clickCount} {column},{row}";
                yield return new GameInput(GameKeyRules.Enter, false, column, row);
            }
            else if (key == GameKeyRules.Escape)
            {
                yield return new GameInput(GameKeyRules.Escape, false);
            }
        }
    }

    private static readonly (Keys Key, byte Code)[] Extended =
    [
        (Keys.Up, 72), (Keys.Down, 80), (Keys.Left, 75), (Keys.Right, 77),
        (Keys.PageUp, 73), (Keys.PageDown, 81), (Keys.Home, 71), (Keys.End, 79),
    ];

    private static readonly (Keys Key, byte Code)[] NumberPad =
    [
        (Keys.NumPad8, 72), (Keys.NumPad2, 80), (Keys.NumPad4, 75), (Keys.NumPad6, 77),
        (Keys.NumPad9, 73), (Keys.NumPad3, 81), (Keys.NumPad7, 71), (Keys.NumPad1, 79),
    ];

    private static readonly (Keys Key, char Code)[] ControlKeys =
    [
        (Keys.S, (char)19), (Keys.U, (char)21), (Keys.D, (char)4), (Keys.C, (char)3),
    ];
}
