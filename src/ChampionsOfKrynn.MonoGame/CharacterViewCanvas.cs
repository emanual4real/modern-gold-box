using ChampionsOfKrynn.Presentation.Characters;
using Microsoft.Xna.Framework.Input;
using ModernGoldBox.Presentation;
using ModernGoldBox.MonoGame;

namespace ChampionsOfKrynn.MonoGame;

/// <summary>
/// The host side of a <see cref="CharacterViewSession"/> on the canvas, for every screen that shows one (the party menu, camp, combat,
/// shop and loot): gives it the canvas, the keys, the mouse and the time, and tells the screen when it has something to act on.
/// </summary>
internal sealed class CharacterViewCanvas(
    IndexedCanvas canvas,
    CanvasText? text,
    Func<CharacterViewSession?> viewOf,
    Func<bool> viewIsUp,
    Action answered)
{
    private readonly ScreenPointerMapper pointerMapper = new();
    private readonly InputEdgeTracker<bool> pointer = new();

    private CharacterViewSession? View => text is not null && viewIsUp() ? viewOf() : null;

    /// <summary>Tracks the mouse button; the screen calls it once a frame.</summary>
    public void TrackPointer(MouseState mouse) => pointer.Update(mouse.LeftButton == ButtonState.Pressed ? [true] : []);

    /// <summary>Draws a view that is up and not yet on the canvas; false when there is none.</summary>
    public bool Sync()
    {
        if (View is not { } view)
        {
            return false;
        }
        Report(view.Open(text!, canvas));
        return true;
    }

    /// <summary>One frame: a click or a key, then the time for the messages.</summary>
    public void Update(
        Func<Keys, bool> pressed,
        MouseState mouse,
        (int X, int Y, int Width, int Height) frame,
        double elapsedSeconds)
    {
        if (!Sync() || View is not { } view)
        {
            return;
        }
        if (pointer.IsPressed(true) && frame.Width > 0 &&
            pointerMapper.TryMap(mouse.X, mouse.Y, frame.X, frame.Y, frame.Width, frame.Height, out var column, out var row))
        {
            Report(view.PressClick(column, row));
        }
        else if (pressed(Keys.Back))
        {
            Report(view.PressKey('\b'));
        }
        else if (MenuKeys.Of(pressed) is var (key, extended))
        {
            Report(view.PressKey(key, extended));
        }
        // A key that left the view has nothing left to advance.
        if (View is { } still && ReferenceEquals(still, view))
        {
            Report(view.Advance(elapsedSeconds * 1000));
        }
    }

    /// <summary>gameio.pas:TranslateMouse: the right button is Escape.</summary>
    public void Escape()
    {
        if (View is { } view)
        {
            Report(view.PressKey((char)27));
        }
    }

    /// <summary>The parts of the frame (pixels) the view draws in the canvas, over the frame in the text grid.</summary>
    public IReadOnlyList<(int X, int Y, int Width, int Height, bool Transparent)> Regions()
    {
        if (View is not { } view)
        {
            return [];
        }
        var cell = CanvasText.CellSize;
        var body = (cell, cell, 38 * cell, 22 * cell, true);
        // While an item is being used the bottom line is the host's.
        return view.ItemUseRequest is null ? [body, (0, 24 * cell, canvas.Width, cell, false)] : [body];
    }

    private void Report(CharacterViewResult result)
    {
        if (result.Kind != CharacterViewResultKind.Continue)
        {
            answered();
        }
    }
}
