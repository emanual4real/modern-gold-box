using ChampionsOfKrynn.Presentation.Camp;
using Microsoft.Xna.Framework.Input;
using ModernGoldBox.Presentation;
using ModernGoldBox.Presentation.Menus;

namespace ChampionsOfKrynn.MonoGame;

/// <summary>
/// The camp's screens on the shared canvas. The session runs the camp menu and everything under it (<see cref="CampScreens"/>); this
/// feeds it the keys and clicks and says which parts of the canvas show. The map's Cast, an item's spell, the Quit question and the
/// save slots are its own.
/// </summary>
internal sealed class MonoGameCampMenus
{
    private const int MessageTop = 17;
    private const int MessageBottom = 22;

    private readonly IndexedCanvas canvas;
    private readonly CanvasText? text;
    private readonly ScreenPointerMapper pointerMapper = new();
    private readonly InputEdgeTracker<bool> pointer = new();
    private readonly MenuClickContext context = new() { Interface = InterfaceState.Camping };
    private HorizontalMenuView? view;
    private CastScreen? cast;
    private CampScreenSession? session;
    private Kind kind;
    private bool open;
    private string? ruleBookShown;

    private enum Kind
    {
        None,
        Screens,
        YesNo,
        Cast,
        Slots,
    }

    public MonoGameCampMenus(IndexedCanvas canvas, CanvasText? text)
    {
        this.canvas = canvas;
        this.text = text;
    }

    public bool IsShown => open;

    /// <summary>The rule-book question (camp.pas:140-166) and its reply line, on the shared canvas over the frame the text grid draws.</summary>
    public void SyncRuleBook(CampScreenSession session)
    {
        var question = session.CopyProtectionQuestion;
        if (question is null || text is null)
        {
            if (ruleBookShown is not null)
            {
                CanvasText.ClearRect(canvas, 1, 2, 38, 8);
                CanvasText.ClearRect(canvas, 0, 24, 39, 24);
                ruleBookShown = null;
            }
            return;
        }
        var wanted = $"{question.WordNumber}|{question.Heading}|{question.PageNumber}|{question.Journal}|{session.TextInput}";
        if (wanted == ruleBookShown)
        {
            return;
        }
        ruleBookShown = wanted;
        CanvasText.ClearRect(canvas, 1, 2, 38, 8);
        CampRuleBookScreen.DrawQuestion(canvas, text, question);
        CampRuleBookScreen.DrawReply(canvas, text, session.TextInput);
    }

    /// <summary>The pixels the rule-book question draws (the box transparent over the frame, the reply line opaque).</summary>
    public IReadOnlyList<(int X, int Y, int Width, int Height, bool Transparent)> RuleBookRegions =>
        ruleBookShown is null
            ? []
            :
            [
                (CanvasText.CellSize, 2 * CanvasText.CellSize, 38 * CanvasText.CellSize, 7 * CanvasText.CellSize, true),
                (0, 24 * CanvasText.CellSize, 40 * CanvasText.CellSize, CanvasText.CellSize, false),
            ];

    /// <summary>The parts of the frame (pixels) the menu draws in the canvas.</summary>
    public IReadOnlyList<(int X, int Y, int Width, int Height, bool Transparent)> Regions
    {
        get
        {
            if (!open)
            {
                return [];
            }
            var bottomLine = (0, 24 * CanvasText.CellSize, 40 * CanvasText.CellSize, CanvasText.CellSize, false);
            (int, int, int, int, bool) Window(bool transparent) =>
                (CanvasText.CellSize, MessageTop * CanvasText.CellSize, 38 * CanvasText.CellSize,
                    (MessageBottom - MessageTop + 1) * CanvasText.CellSize, transparent);
            if (kind == Kind.Cast)
            {
                return CastRegions(cast!.ListShown);
            }
            if (kind != Kind.Screens)
            {
                // The save's questions are on row 24; the message window stays as the camp menu left it.
                return [Window(true), bottomLine];
            }
            return session!.MenuShown switch
            {
                CampShown.Cast => CastRegions(session.MenuCastScreen!.ListShown),
                CampShown.Preparation => PreparationRegions,
                CampShown.Rest => [Window(false), bottomLine],
                CampShown.Display =>
                [
                    (CanvasText.CellSize, 4 * CanvasText.CellSize, 38 * CanvasText.CellSize, 19 * CanvasText.CellSize, false),
                    bottomLine,
                ],
                _ => [Window(true), bottomLine],
            };
        }
    }

    // The Memorize and Scribe screen: the message window and the bottom line over the camp screen, or the inside of the list's frame, whose
    // border and rules are the text grid's.
    private IReadOnlyList<(int X, int Y, int Width, int Height, bool Transparent)> PreparationRegions
    {
        get
        {
            static (int, int, int, int, bool) Rows(int top, int bottom) =>
                (CanvasText.CellSize, top * CanvasText.CellSize, 38 * CanvasText.CellSize, (bottom - top + 1) * CanvasText.CellSize, false);
            var bottomLine = (0, 24 * CanvasText.CellSize, 40 * CanvasText.CellSize, CanvasText.CellSize, false);
            return session!.ListFrame switch
            {
                SpellListFrame.TitleInset => [Rows(1, 1), Rows(3, MessageBottom), bottomLine],
                SpellListFrame.Memorize => [Rows(1, 1), Rows(3, 16), Rows(18, MessageBottom), bottomLine],
                _ => [Rows(MessageTop, MessageBottom), bottomLine],
            };
        }
    }

    // The Cast screen: the inside of the list's frame, whose border and rules are the text grid's, or the message window and the bottom
    // line over the camp screen or the item sheet.
    private static IReadOnlyList<(int X, int Y, int Width, int Height, bool Transparent)> CastRegions(bool listShown)
    {
            static (int, int, int, int, bool) Rows(int top, int bottom) =>
                (CanvasText.CellSize, top * CanvasText.CellSize, 38 * CanvasText.CellSize, (bottom - top + 1) * CanvasText.CellSize, false);
            var bottomLine = (0, 24 * CanvasText.CellSize, 40 * CanvasText.CellSize, CanvasText.CellSize, false);
            return listShown ? [Rows(1, 1), Rows(3, MessageBottom), bottomLine] : [Rows(MessageTop, MessageBottom), bottomLine];
    }

    /// <summary>True while a Cast screen's spell list is what is up, so the camp screen is not drawn behind it.</summary>
    public bool CastListShown => open && (kind == Kind.Cast && cast is { ListShown: true } ||
        kind == Kind.Screens && session!.MenuShown == CampShown.Cast && session.MenuCastScreen is { ListShown: true });

    /// <summary>True once a cast has drawn the camp screen again over the item sheet it started from.</summary>
    public bool CastInterfaceShown => open && kind == Kind.Cast && cast is { InterfaceShown: true };

    /// <summary>Keeps what is on the canvas in step with the session.</summary>
    public bool Sync(CampScreenSession current)
    {
        session = current;
        if (text is null)
        {
            // With no font there is no shared screen to cast on; the camp itself does not start without one.
            current.LeaveCast(false);
        }
        var wanted = text is null
            ? Kind.None
            : current.Mode == CampScreenMode.Cast
                ? Kind.Cast
            : current.SharedSaveSlot
                ? Kind.Slots
            : current.SharedQuestion is not null &&
              current.SaveMessage is null &&
              current.CastMessages.Count == 0
                ? Kind.YesNo
            : current.Mode == CampScreenMode.Menus &&
              current.CastMessages.Count == 0 &&
              current.MapCommand is null
                ? Kind.Screens
                : Kind.None;
        if (open && wanted != kind)
        {
            Close();
        }
        if (wanted == Kind.None)
        {
            return false;
        }
        if (wanted == Kind.Screens)
        {
            current.Refresh();
        }
        else if (!open)
        {
            view ??= new HorizontalMenuView(text!, new HorizontalMenu());
            CanvasText.ClearRect(canvas, 0, 24, 39, 24);
            switch (wanted)
            {
                case Kind.Cast:
                    CanvasText.ClearRect(canvas, 1, MessageTop, 38, MessageBottom);
                    // camp.pas:281-309 NoncombatCastMenu, or one cast from an item (viewchar.pas:760-817).
                    cast = new CastScreen(text!, new PartyRosterPanel(text!), current.CastScreenHost);
                    switch (current.CastKind)
                    {
                        case CampCastKind.Scroll:
                            cast.OpenScroll(canvas);
                            break;
                        case CampCastKind.Item:
                            cast.OpenSpell(canvas, current.ItemSpell, true);
                            break;
                        default:
                            cast.Open(canvas);
                            break;
                    }
                    break;
                case Kind.Slots:
                    CampSlotMenu.OpenSave(view, canvas);
                    break;
                case Kind.YesNo:
                    // camp.pas:1342, DKK's wording (compare/camp.md CA-10); the source's question is 'Quit TO DOS '. The default is No
                    // (menucore.pas:747).
                    view.OpenYesNo(canvas, current.SharedQuestion!.Value.Query, current.SharedQuestion.Value.Default);
                    break;
            }
        }
        kind = wanted;
        open = true;
        return true;
    }

    // After a key, a click or time: the interface is drawn every frame, so the screen goes on at once when it waits for that, and the
    // camp takes over once it has closed.
    private void CastAnswered(CampScreenSession current)
    {
        if (cast is { WantsInterface: true })
        {
            cast.InterfaceRedrawn(canvas);
        }
        if (cast is { IsOpen: false } closed)
        {
            Close();
            current.LeaveCast(closed.NeedsRedraw);
        }
    }

    public void Close()
    {
        if (open)
        {
            // Leaving for the save's questions keeps the camp's message; any other screen starts on a clear canvas.
            if (kind == Kind.Cast ||
                kind == Kind.Screens && session!.Mode is not (CampScreenMode.SaveSlot or CampScreenMode.ConfirmQuitAfterSave))
            {
                CanvasText.ClearRect(canvas, 1, 1, 38, MessageBottom);
            }
            CanvasText.ClearRect(canvas, 0, 24, 39, 24);
            cast = null;
        }
        open = false;
    }

    /// <summary>One frame of input: a click, or a key (<paramref name="pressed"/> says which keys went down this frame).</summary>
    public void Update(
        CampScreenSession current,
        Func<Keys, bool> pressed,
        MouseState mouse,
        int viewportX,
        int viewportY,
        int viewportWidth,
        int viewportHeight,
        double elapsedSeconds,
        bool anyPressed)
    {
        pointer.Update(mouse.LeftButton == ButtonState.Pressed ? [true] : []);
        if (!open)
        {
            return;
        }
        (int Column, int Row)? click = pointer.IsPressed(true) && viewportWidth > 0 &&
            pointerMapper.TryMap(mouse.X, mouse.Y, viewportX, viewportY, viewportWidth, viewportHeight, out var column, out var row)
                ? (column, row)
                : null;
        var key = SharedMenuKeys.Of(pressed);
        if (kind == Kind.Screens)
        {
            current.Advance(elapsedSeconds * 1000);
            if (click is { } cell)
            {
                current.PressClick(cell.Column, cell.Row);
            }
            else if (key is { } typed)
            {
                current.PressKey(typed.Character, typed.Extended);
            }
            else if (anyPressed && current.MenuShown == CampShown.Rest)
            {
                // gametime.pas:CampRest: any key asks whether to stop.
                current.PressKey('\0', false);
            }
            if (current.Mode != CampScreenMode.Menus)
            {
                // Cleared now: the next screen may draw before the next Sync.
                Close();
            }
            return;
        }
        if (kind == Kind.Cast && cast is { } casting)
        {
            casting.Advance(canvas, elapsedSeconds * 1000);
            if (click is { } cell)
            {
                casting.PressClick(canvas, cell.Column, cell.Row);
            }
            else if (key is { } typed)
            {
                casting.PressKey(canvas, typed.Character, typed.Extended);
            }
            CastAnswered(current);
            return;
        }
        byte? answer = null;
        if (click is { } at)
        {
            answer = view!.PressClick(canvas, at.Column, at.Row, context)?.Value;
        }
        else if (key is { } typed)
        {
            answer = view!.PressKey(canvas, typed.Character, typed.Extended);
        }
        if (answer is not { } chosen)
        {
            return;
        }
        if (kind == Kind.Slots)
        {
            var slot = CampSlotMenu.Answer(chosen, view!.Menu.ExtendedKey, out var leave);
            if (slot is null && !leave)
            {
                // Any other extended key asks again (saveload.pas:762-765, DKK 855-860).
                CampSlotMenu.OpenSave(view, canvas);
                return;
            }
            Close();
            current.ChooseSaveSlot(slot);
            return;
        }
        if (view!.Menu.ExtendedKey)
        {
            // YesNoMenu asks again on Escape or an arrow (menucore.pas:742-752).
            view.OpenYesNo(canvas, current.SharedQuestion!.Value.Query, current.SharedQuestion.Value.Default);
            return;
        }
        Close();
        current.ChooseYesNo(chosen == 0);
    }

    public void Reset()
    {
        Close();
        CanvasText.ClearRect(canvas, 1, 1, 38, MessageBottom);
        pointer.Reset([]);
    }
}
