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
/// The keyboard, mouse and stick of the window as the original's input: gameio.pas:ReadGameKey and its Ctrl keys, TranslateMouse (the
/// left button is Enter with a click, the right button Escape), TranslateJoystick (the stick's zone as a numpad key, button 1 Enter, button 2
/// Escape). The window supplies the states each update; the typed characters come from the window's text input.
/// </summary>
// PORT DEFECT: the stick is a gamepad's left stick and the first two buttons; the original's calibration and its first-start questions
// (joystick.pas:CalibrateJoystick, chargen.pas:CalibrateJoystickInWindow) are not asked, since a modern host reports a centered stick.
// The stick's dead zone is half the travel (the zone thresholds below).
public sealed class DkkInput(GameKeyState keyState)
{
    private static readonly ushort[] StickThresholds = [250, 350, 500, 650, 750];

    private readonly InputEdgeTracker<Keys> keys = new();
    private readonly ScreenPointerMapper mapper = new();
    private readonly Queue<char> typed = new();
    private ButtonState previousLeft;
    private ButtonState previousRight;
    private int previousZone = 8;
    private int previousButton;

    public GameKeyState State => keyState;

    /// <summary>A character typed in the window (the window's text input).</summary>
    public void Type(char character)
    {
        if (character is >= ' ' and < (char)127)
        {
            typed.Enqueue(character);
        }
    }

    /// <summary>The keys of this update in the order the original's loop would see them.</summary>
    public IEnumerable<GameInput> Poll(
        KeyboardState keyboard,
        MouseState mouse,
        GamePadState pad,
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
        if (special != 0 && frame.Width > 0 && frame.Height > 0)
        {
            var (click, key) = GameKeyRules.TranslateMouse(special);
            keyState.MouseClick = click;
            if (key == GameKeyRules.Enter
                && mapper.TryMap(mouse.X, mouse.Y, frame.X, frame.Y, frame.Width, frame.Height, out var column, out var row))
            {
                yield return new GameInput(GameKeyRules.Enter, false, column, row);
            }
            else if (key == GameKeyRules.Escape)
            {
                yield return new GameInput(GameKeyRules.Escape, false);
            }
        }

        // gameio.pas:TranslateJoystick: a stick leaving the center, or a button going down, is one key.
        if (pad.IsConnected)
        {
            var x = (ushort)((pad.ThumbSticks.Left.X + 1f) * 500);
            var y = (ushort)((1f - pad.ThumbSticks.Left.Y) * 500);
            var zone = PointerRules.JoyZone(x, y, StickThresholds, StickThresholds);
            var button = PointerRules.JoystickButton(
                pad.Buttons.A == ButtonState.Pressed,
                pad.Buttons.B == ButtonState.Pressed);
            if ((zone != previousZone || button != previousButton) && (zone < 8 || button != 0))
            {
                if (GameKeyRules.TranslateJoystick(button, zone) is (true, { } key))
                {
                    yield return JoystickInput(key);
                }
            }
            previousZone = zone;
            previousButton = button;
        }
    }

    // A numpad digit key is the menu's own arrow in the original (digitKeys); the stick's keys 49..57 act as typed digits.
    private static GameInput JoystickInput(char key) => new(key, false);

    private static readonly (Keys Key, byte Code)[] Extended =
    [
        (Keys.Up, 72), (Keys.Down, 80), (Keys.Left, 75), (Keys.Right, 77),
        (Keys.PageUp, 73), (Keys.PageDown, 81), (Keys.Home, 71), (Keys.End, 79),
    ];

    private static readonly (Keys Key, char Code)[] ControlKeys =
    [
        (Keys.S, (char)19), (Keys.U, (char)21), (Keys.D, (char)4), (Keys.C, (char)3),
    ];
}
