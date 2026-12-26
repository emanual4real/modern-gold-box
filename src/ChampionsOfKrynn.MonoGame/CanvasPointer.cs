using Microsoft.Xna.Framework.Input;
using ModernGoldBox.Presentation;

namespace ChampionsOfKrynn.MonoGame;

/// <summary>Turns a press of the left mouse button into the character cell of the canvas it was on.</summary>
internal sealed class CanvasPointer
{
    private readonly ScreenPointerMapper mapper = new();
    private readonly InputEdgeTracker<bool> buttons = new();

    /// <summary>Call once a frame; the cell clicked this frame, or null.</summary>
    public (int Column, int Row)? Click(MouseState mouse, (int X, int Y, int Width, int Height) frame)
    {
        buttons.Update(mouse.LeftButton == ButtonState.Pressed ? [true] : []);
        return buttons.IsPressed(true) && frame.Width > 0 &&
            mapper.TryMap(mouse.X, mouse.Y, frame.X, frame.Y, frame.Width, frame.Height, out var column, out var row)
                ? (column, row)
                : null;
    }
}
