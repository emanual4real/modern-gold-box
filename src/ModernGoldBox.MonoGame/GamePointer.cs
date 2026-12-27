using Microsoft.Xna.Framework.Input;

namespace ModernGoldBox.MonoGame;

/// <summary>
/// The mouse as a game reads it: <see cref="WindowPointer"/>, with no button down while the player has the mouse off (gameio.pas reads
/// the mouse only while GDVars.mousePresent is set).
/// </summary>
public sealed class GamePointer(MouseSettings settings)
{
    public bool On { get; private set; } = settings.MouseOn();

    public void Switch(bool on)
    {
        On = on;
        settings.SaveMouse(on);
    }

    public MouseState GetState() => Filter(WindowPointer.GetState(), On);

    /// <summary>The state a game sees: unchanged with the mouse on; else the position with every button up and the wheel still.</summary>
    public static MouseState Filter(MouseState state, bool on) => on
        ? state
        : new MouseState(state.X, state.Y, 0, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released,
            ButtonState.Released);
}
