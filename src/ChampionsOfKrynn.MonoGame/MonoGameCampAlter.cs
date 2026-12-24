using ChampionsOfKrynn.Presentation.Camp;
using Microsoft.Xna.Framework.Input;
using ModernGoldBox.Presentation;
using ModernGoldBox.Presentation.Menus;

namespace ChampionsOfKrynn.MonoGame;

/// <summary>
/// The camp's Alter menu on the shared canvas: Order, Drop, Speed, Icon, Level (camp.pas:CampAlterMenu and the menus under it), the
/// shared <see cref="CampAlterMenu"/>. Active while the camp session is in its Alter mode and the font is known; Drop and Icon hand over
/// to the session's own flows, which come back to Alter.
/// </summary>
// DECIDED (user, 2026-12-24): DKK's Alter menu for both games (compare/camp.md CA-8, CA-10, CA-11): no Pics toggle, DKK's wording, the
// mouse works. CoK camp.pas:916-960 has Pics and animation choices.
internal sealed class MonoGameCampAlter
{
    private const int MessageTop = 17;
    private const int MessageBottom = 22;

    private readonly IndexedCanvas canvas;
    private readonly CanvasText? text;
    private readonly ScreenPointerMapper pointerMapper = new();
    private readonly InputEdgeTracker<bool> pointer = new();
    private readonly MenuClickContext context = new() { Interface = InterfaceState.Camping };
    private HorizontalMenuView? view;
    private CampAlterMenu? menu;
    private CampAlterState? state;
    private bool open;

    public MonoGameCampAlter(IndexedCanvas canvas, CanvasText? text)
    {
        this.canvas = canvas;
        this.text = text;
    }

    /// <summary>True while the shared menu is up and draws the bottom line and the message window.</summary>
    public bool IsShown => open;

    /// <summary>The parts of the frame (pixels) the menu draws in the canvas.</summary>
    public IReadOnlyList<(int X, int Y, int Width, int Height, bool Transparent)> Regions =>
        open
            ?
            [
                (CanvasText.CellSize, MessageTop * CanvasText.CellSize, 38 * CanvasText.CellSize,
                    (MessageBottom - MessageTop + 1) * CanvasText.CellSize, true),
                (0, 24 * CanvasText.CellSize, 40 * CanvasText.CellSize, CanvasText.CellSize, false),
            ]
            : [];

    /// <summary>Keeps the menu in step with the session: opened when the session is in Alter, closed when it is not.</summary>
    public bool Sync(CampScreenSession session)
    {
        if (text is null || session.Mode != CampScreenMode.Alter)
        {
            if (open)
            {
                Close();
            }
            return false;
        }
        if (!open)
        {
            state = new CampAlterState(session.Session);
            view = new HorizontalMenuView(text, new HorizontalMenu());
            menu = new CampAlterMenu(text, view, new PartyRosterPanel(text), state);
            CanvasText.ClearRect(canvas, 1, MessageTop, 38, MessageBottom);
            CanvasText.ClearRect(canvas, 0, 24, 39, 24);
            menu.Open(canvas);
            open = true;
        }
        return true;
    }

    public void Close()
    {
        if (open)
        {
            CanvasText.ClearRect(canvas, 1, MessageTop, 38, MessageBottom);
            CanvasText.ClearRect(canvas, 0, 24, 39, 24);
        }
        open = false;
    }

    /// <summary>One frame of input: a click, or a key (<paramref name="pressed"/> says which keys went down this frame).</summary>
    public void Update(
        CampScreenSession session,
        Func<Keys, bool> pressed,
        MouseState mouse,
        int viewportX,
        int viewportY,
        int viewportWidth,
        int viewportHeight)
    {
        pointer.Update(mouse.LeftButton == ButtonState.Pressed ? [true] : []);
        if (!open || view is null || menu is null)
        {
            return;
        }
        byte? answer = null;
        if (pointer.IsPressed(true) &&
            viewportWidth > 0 &&
            pointerMapper.TryMap(mouse.X, mouse.Y, viewportX, viewportY, viewportWidth, viewportHeight, out var column, out var row))
        {
            answer = view.PressClick(canvas, column, row, context)?.Value;
        }
        else if (SharedMenuKeys.Of(pressed) is { } key)
        {
            answer = view.PressKey(canvas, key.Character, key.Extended);
        }
        if (answer is not { } chosen)
        {
            return;
        }
        session.NoteMenuInput();
        switch (menu.Answer(canvas, chosen, view.Menu.ExtendedKey))
        {
            case CampAlterOutcome.Exit:
                Close();
                session.LeaveAlter();
                break;
            case CampAlterOutcome.Drop:
                Close();
                session.BeginAlterDrop();
                break;
            case CampAlterOutcome.Icon:
                Close();
                session.BeginAlterIcon();
                break;
        }
    }

    public void Reset()
    {
        Close();
        pointer.Reset([]);
    }
}
