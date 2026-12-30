using Microsoft.Xna.Framework.Input;
using ModernGoldBox.Presentation;

namespace ModernGoldBox.MonoGame;

/// <summary>
/// The mouse's button presses as the games take them (DKK gameio.pas:TranslateMouse): the left button is a click at a
/// character cell, the right button Escape.
/// </summary>
public sealed class MouseButtons
{
    private readonly ScreenPointerMapper mapper = new();
    private ButtonState previousLeft;
    private ButtonState previousRight;

    /// <summary>Takes the buttons held now as already seen, after something else had the mouse.</summary>
    public void Reset(MouseState mouse) => (previousLeft, previousRight) = (mouse.LeftButton, mouse.RightButton);

    /// <summary>The button newly pressed: 1 left, 2 right, 0 none.</summary>
    public int Pressed(MouseState mouse)
    {
        var button = mouse.LeftButton == ButtonState.Pressed && previousLeft == ButtonState.Released ? 1
            : mouse.RightButton == ButtonState.Pressed && previousRight == ButtonState.Released ? 2
            : 0;
        Reset(mouse);
        return button;
    }

    /// <summary>The character cell under the pointer, or null outside the game's frame.</summary>
    public (int Column, int Row)? Cell(MouseState mouse, (int X, int Y, int Width, int Height) frame) =>
        frame.Width > 0 && frame.Height > 0 &&
        mapper.TryMap(mouse.X, mouse.Y, frame.X, frame.Y, frame.Width, frame.Height, out var column, out var row)
            ? (column, row)
            : null;
}
