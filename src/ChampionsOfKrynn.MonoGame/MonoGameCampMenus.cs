using ChampionsOfKrynn.Presentation.Camp;
using Microsoft.Xna.Framework.Input;
using ModernGoldBox.Presentation;
using ModernGoldBox.Presentation.Menus;

namespace ChampionsOfKrynn.MonoGame;

/// <summary>
/// The camp's menus on the shared canvas: the camp menu (<see cref="CampCommandMenu"/>: Save View Magic Rest Alter Fix Exit) and the Alter
/// menu under it (<see cref="CampAlterMenu"/>: Order, Drop, Speed, Icon, Level). Each is up while the camp session is in its mode and the
/// font is known; the other choices hand over to the session's own flows, which come back to one of the two.
/// </summary>
// DECIDED (user, 2026-12-24): DKK's menus for both games (compare/camp.md CA-8, CA-10, CA-11): no Pics toggle, DKK's wording, the
// mouse works. CoK camp.pas:916-960 has Pics and animation choices.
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
    private CampAlterMenu? menu;
    private CampCommandMenu? commandMenu;
    private CampMagicMenu? magicMenu;
    private RestScreen? rest;
    private VerticalMenuView? displayList;
    private CastScreen? cast;
    private CampScreenSession? built;
    private bool commandsSeen;
    private Kind kind;
    private CampAlterState? state;
    private bool open;
    private SpellPreparationScreen? preparation;
    private PartyRosterPanel? roster;
    private string? ruleBookShown;

    private enum Kind
    {
        None,
        Commands,
        Magic,
        Alter,
        YesNo,
        Rest,
        Display,
        Cast,
        Slots,
        Preparation,
    }

    public MonoGameCampMenus(IndexedCanvas canvas, CanvasText? text)
    {
        this.canvas = canvas;
        this.text = text;
    }

    /// <summary>True while the shared menu is up and draws the bottom line and the message window.</summary>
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
    public IReadOnlyList<(int X, int Y, int Width, int Height, bool Transparent)> Regions =>
        !open
            ? []
            : kind == Kind.Cast
            ? CastRegions
            : kind == Kind.Preparation
            ? PreparationRegions
            : kind == Kind.Rest
            ?
            [
                (CanvasText.CellSize, MessageTop * CanvasText.CellSize, 38 * CanvasText.CellSize,
                    (MessageBottom - MessageTop + 1) * CanvasText.CellSize, false),
                (0, 24 * CanvasText.CellSize, 40 * CanvasText.CellSize, CanvasText.CellSize, false),
            ]
            : kind == Kind.Display
            ?
            [
                (CanvasText.CellSize, 4 * CanvasText.CellSize, 38 * CanvasText.CellSize, 19 * CanvasText.CellSize, false),
                (0, 24 * CanvasText.CellSize, 40 * CanvasText.CellSize, CanvasText.CellSize, false),
            ]
            : kind is Kind.Commands or Kind.Magic or Kind.YesNo or Kind.Slots
            ? [(0, 24 * CanvasText.CellSize, 40 * CanvasText.CellSize, CanvasText.CellSize, false)]
            :
            [
                (CanvasText.CellSize, MessageTop * CanvasText.CellSize, 38 * CanvasText.CellSize,
                    (MessageBottom - MessageTop + 1) * CanvasText.CellSize, true),
                (0, 24 * CanvasText.CellSize, 40 * CanvasText.CellSize, CanvasText.CellSize, false),
            ];

    // The Memorize and Scribe screen: the message window and the bottom line over the camp screen, or the inside of the list's frame, whose
    // border and rules are the text grid's.
    private IReadOnlyList<(int X, int Y, int Width, int Height, bool Transparent)> PreparationRegions
    {
        get
        {
            static (int, int, int, int, bool) Rows(int top, int bottom) =>
                (CanvasText.CellSize, top * CanvasText.CellSize, 38 * CanvasText.CellSize, (bottom - top + 1) * CanvasText.CellSize, false);
            var bottomLine = (0, 24 * CanvasText.CellSize, 40 * CanvasText.CellSize, CanvasText.CellSize, false);
            return preparationFrame switch
            {
                SpellListFrame.TitleInset => [Rows(1, 1), Rows(3, MessageBottom), bottomLine],
                SpellListFrame.Memorize => [Rows(1, 1), Rows(3, 16), Rows(18, MessageBottom), bottomLine],
                _ => [Rows(MessageTop, MessageBottom), bottomLine],
            };
        }
    }

    private SpellListFrame preparationFrame;

    // The Cast screen: the inside of the list's frame, whose border and rules are the text grid's, or the message window and the bottom
    // line over the camp screen or the item sheet.
    private IReadOnlyList<(int X, int Y, int Width, int Height, bool Transparent)> CastRegions
    {
        get
        {
            static (int, int, int, int, bool) Rows(int top, int bottom) =>
                (CanvasText.CellSize, top * CanvasText.CellSize, 38 * CanvasText.CellSize, (bottom - top + 1) * CanvasText.CellSize, false);
            var bottomLine = (0, 24 * CanvasText.CellSize, 40 * CanvasText.CellSize, CanvasText.CellSize, false);
            return CastListShown ? [Rows(1, 1), Rows(3, MessageBottom), bottomLine] : [Rows(MessageTop, MessageBottom), bottomLine];
        }
    }

    /// <summary>True while the Cast screen's spell list is what is up, so the camp screen is not drawn behind it.</summary>
    public bool CastListShown => open && kind == Kind.Cast && cast is { ListShown: true };

    /// <summary>True once a cast has drawn the camp screen again over the item sheet it started from.</summary>
    public bool CastInterfaceShown => open && kind == Kind.Cast && cast is { InterfaceShown: true };

    /// <summary>True while the Alter menu is up.</summary>
    public bool AlterShown => open && kind == Kind.Alter;

    /// <summary>True while the camp menu is up.</summary>
    public bool CommandsShown => open && kind == Kind.Commands;

    /// <summary>Keeps the menus in step with the session: the camp menu in its Commands mode, the Alter menu in Alter, none otherwise.</summary>
    public bool Sync(CampScreenSession session)
    {
        var preparing = session.Mode is CampScreenMode.Memorize or CampScreenMode.Scribe;
        if (text is null && preparing)
        {
            // With no font there is no shared screen to choose spells on.
            session.LeaveSpellPreparation();
            preparing = false;
        }
        if (text is null)
        {
            session.LeaveCast(false);
            session.LeaveRest();
            if (session.Mode == CampScreenMode.Alter)
            {
                session.LeaveAlter();
            }
            if (session.Mode == CampScreenMode.Display)
            {
                session.LeaveDisplay();
            }
        }
        var wanted = text is null
            ? Kind.None
            : preparing
                ? Kind.Preparation
            : session.Mode == CampScreenMode.Alter
                ? Kind.Alter
                : session.Mode == CampScreenMode.Cast
                    ? Kind.Cast
                : session.Mode == CampScreenMode.Display && session.CastMessages.Count == 0
                    ? Kind.Display
                : session.Mode == CampScreenMode.Resting
                    ? Kind.Rest
                : session.SharedSaveSlot
                    ? Kind.Slots
                : session.SharedQuestion is not null &&
                  session.SaveMessage is null &&
                  session.CastMessages.Count == 0
                    ? Kind.YesNo
                : session.Mode == CampScreenMode.Magic &&
                  session.PleaseWait.Text is null &&
                  session.CastMessages.Count == 0 &&
                  session.MapCommand is null
                    ? Kind.Magic
                : session.Mode == CampScreenMode.Commands &&
                  session.SaveMessage is null &&
                  session.PleaseWait.Text is null &&
                  session.CastMessages.Count == 0 &&
                  session.MapCommand is null
                    ? Kind.Commands
                    : Kind.None;
        if (open && wanted != kind)
        {
            Close();
        }
        if (wanted == Kind.None)
        {
            return false;
        }
        if (!open)
        {
            var freshCamp = !ReferenceEquals(built, session);
            if (freshCamp)
            {
                // One set of menus per camp, so the Magic menu keeps its highlighted word through the flows it starts.
                built = session;
                state = new CampAlterState(session.Session);
                view = new HorizontalMenuView(text!, new HorizontalMenu());
                var panel = new PartyRosterPanel(text!);
                roster = panel;
                menu = new CampAlterMenu(text!, view, panel, state);
                commandMenu = new CampCommandMenu(view, panel, state);
                magicMenu = new CampMagicMenu(view, panel, state);
                commandsSeen = true;
            }
            CanvasText.ClearRect(canvas, 1, MessageTop, 38, MessageBottom);
            CanvasText.ClearRect(canvas, 0, 24, 39, 24);
            switch (wanted)
            {
                case Kind.Alter:
                    menu!.Open(canvas);
                    break;
                case Kind.Magic:
                    // The first word when the player comes from the camp menu; the word last chosen after a flow.
                    if (commandsSeen)
                    {
                        magicMenu!.Begin(canvas);
                    }
                    else
                    {
                        magicMenu!.Open(canvas);
                    }
                    commandsSeen = false;
                    break;
                case Kind.Preparation:
                    preparationFrame = SpellListFrame.None;
                    preparation = new SpellPreparationScreen(text!, roster!, session.SpellPreparation);
                    if (session.Mode == CampScreenMode.Scribe)
                    {
                        preparation.OpenScribe(canvas);
                    }
                    else
                    {
                        preparation.OpenMemorize(canvas);
                    }
                    preparationFrame = session.ListFrame;
                    break;
                case Kind.Cast:
                    // camp.pas:281-309 NoncombatCastMenu, or one cast from an item (viewchar.pas:760-817).
                    cast = new CastScreen(text!, roster!, session.CastScreenHost);
                    switch (session.CastKind)
                    {
                        case CampCastKind.Scroll:
                            cast.OpenScroll(canvas);
                            break;
                        case CampCastKind.Item:
                            cast.OpenSpell(canvas, session.ItemSpell, true);
                            break;
                        default:
                            cast.Open(canvas);
                            break;
                    }
                    break;
                case Kind.Display:
                    // camp.pas:572-667 CampDisplayMenu: the spell effects on each member, in a framed list (the frame is the text grid's).
                    displayList = new VerticalMenuView(text!, view!, context);
                    EffectListScreen.Open(displayList, view.Menu, canvas, session.DisplayRows);
                    break;
                case Kind.Rest:
                    // camp.pas:CampFixMenu, or RestForSpellPrep with Rest highlighted (the Magic menu's Rest keeps its word).
                    rest = new RestScreen(text!, roster!, session.RestScreenHost);
                    if (session.RestIsFix)
                    {
                        rest.OpenFix(canvas);
                    }
                    else
                    {
                        rest.OpenRest(canvas, session.RestActionSelection + 1);
                    }
                    break;
                case Kind.Slots:
                    CampSlotMenu.OpenSave(view!, canvas);
                    break;
                case Kind.YesNo:
                    // camp.pas:1342, DKK's wording (compare/camp.md CA-10); the source's question is 'Quit TO DOS '. The default is No
                    // (menucore.pas:747).
                    view.OpenYesNo(canvas, session.SharedQuestion!.Value.Query, session.SharedQuestion.Value.Default);
                    break;
                default:
                    if (freshCamp)
                    {
                        commandMenu!.Begin(canvas);
                    }
                    else
                    {
                        commandMenu!.Open(canvas);
                    }
                    commandsSeen = true;
                    break;
            }
            kind = wanted;
            open = true;
        }
        SetPartyPanel(session, wanted);
        return true;
    }

    // menucore.pas:232-263 (DKK HandlePartyClick): a click on the roster beside the camp picture, in the menus where a member can be
    // chosen. The roster's rows start at 4 (charhlp.pas:DisplayParty).
    private void SetPartyPanel(CampScreenSession session, Kind shown)
    {
        var count = session.Session.Party.Members.Count;
        context.PartyCount = count;
        context.CurrentIndex = IndexOf(session, session.Session.Party.Current);
        context.PartyPanel = shown is Kind.Commands or Kind.Magic ? (17, 38, 4, 3 + count) : default;
    }

    private static int IndexOf(CampScreenSession session, ChampionsOfKrynn.Core.Characters.Character? member)
    {
        var members = session.Session.Party.Members;
        for (var index = 0; index < members.Count; index++)
        {
            if (ReferenceEquals(members[index], member))
            {
                return index;
            }
        }
        return -1;
    }

    private void ClickMember(CampScreenSession session, int index)
    {
        if (session.Session.Party.TrySelectIndex(index))
        {
            if (kind == Kind.Magic)
            {
                magicMenu!.Open(canvas);
            }
            else
            {
                commandMenu!.Open(canvas);
            }
        }
        SetPartyPanel(session, kind);
    }

    // After a key, a click or time: the interface is drawn every frame, so the screen goes on at once when it waits for that, and the
    // camp takes over once it has closed.
    private void CastAnswered(CampScreenSession session)
    {
        if (cast is { WantsInterface: true })
        {
            cast.InterfaceRedrawn(canvas);
        }
        if (cast is { IsOpen: false } closed)
        {
            Close();
            session.LeaveCast(closed.NeedsRedraw);
        }
    }

    // After a key, a click or time: the camp goes back to the Magic menu once the shared screen is over.
    private void PreparationAnswered(CampScreenSession session)
    {
        preparationFrame = session.ListFrame;
        if (preparation is { IsOpen: false })
        {
            Close();
            session.LeaveSpellPreparation();
        }
    }

    public void Close()
    {
        if (open && kind == Kind.Rest)
        {
            rest = null;
        }
        if (open && kind == Kind.Preparation)
        {
            CanvasText.ClearRect(canvas, 1, 1, 38, MessageBottom);
            preparation = null;
        }
        if (open && kind == Kind.Cast)
        {
            CanvasText.ClearRect(canvas, 1, 1, 38, MessageBottom);
            cast = null;
        }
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
        int viewportHeight,
        double elapsedSeconds,
        bool anyPressed)
    {
        pointer.Update(mouse.LeftButton == ButtonState.Pressed ? [true] : []);
        if (!open || view is null)
        {
            return;
        }
        if (kind == Kind.Rest && rest is { } resting)
        {
            resting.Advance(canvas, elapsedSeconds * 1000);
            if (pointer.IsPressed(true) && viewportWidth > 0 &&
                pointerMapper.TryMap(mouse.X, mouse.Y, viewportX, viewportY, viewportWidth, viewportHeight, out var atColumn, out var atRow))
            {
                session.NoteMenuInput();
                resting.PressClick(canvas, atColumn, atRow, context);
            }
            else if (SharedMenuKeys.Of(pressed) is { } pressedKey)
            {
                session.NoteMenuInput();
                resting.PressKey(canvas, pressedKey.Character, pressedKey.Extended);
            }
            else if (anyPressed)
            {
                // gametime.pas:CampRest: any key asks whether to stop.
                resting.PressKey(canvas, '\0', false);
            }
            if (!resting.IsOpen)
            {
                Close();
            }
            return;
        }
        if (kind == Kind.Cast && cast is { } casting)
        {
            casting.Advance(canvas, elapsedSeconds * 1000);
            if (pointer.IsPressed(true) && viewportWidth > 0 &&
                pointerMapper.TryMap(mouse.X, mouse.Y, viewportX, viewportY, viewportWidth, viewportHeight, out var atColumn, out var atRow))
            {
                session.NoteMenuInput();
                casting.PressClick(canvas, atColumn, atRow);
            }
            else if (SharedMenuKeys.Of(pressed) is { } pressedKey)
            {
                session.NoteMenuInput();
                casting.PressKey(canvas, pressedKey.Character, pressedKey.Extended);
            }
            CastAnswered(session);
            return;
        }
        if (kind == Kind.Preparation && preparation is { } screen)
        {
            screen.Advance(canvas, elapsedSeconds * 1000);
            if (pointer.IsPressed(true) && viewportWidth > 0 &&
                pointerMapper.TryMap(mouse.X, mouse.Y, viewportX, viewportY, viewportWidth, viewportHeight, out var atColumn, out var atRow))
            {
                session.NoteMenuInput();
                screen.PressClick(canvas, atColumn, atRow);
            }
            else if (SharedMenuKeys.Of(pressed) is { } pressedKey)
            {
                session.NoteMenuInput();
                screen.PressKey(canvas, pressedKey.Character, pressedKey.Extended);
            }
            PreparationAnswered(session);
            return;
        }
        if (kind == Kind.Display && displayList is not null)
        {
            VerticalMenuResult? ended = null;
            if (pointer.IsPressed(true) && viewportWidth > 0 &&
                pointerMapper.TryMap(mouse.X, mouse.Y, viewportX, viewportY, viewportWidth, viewportHeight, out var listColumn, out var listRow))
            {
                ended = displayList.PressClick(canvas, listColumn, listRow, context);
            }
            else if (SharedMenuKeys.Of(pressed) is { } listKey)
            {
                ended = displayList.PressKey(canvas, listKey.Character, listKey.Extended);
            }
            if (ended is not null)
            {
                session.NoteMenuInput();
                Close();
                session.LeaveDisplay();
            }
            return;
        }
        if (kind == Kind.Alter)
        {
            // Drop's messages stay for the text delay.
            menu!.Advance(canvas, elapsedSeconds * 1000);
        }
        byte? answer = null;
        if (pointer.IsPressed(true) &&
            viewportWidth > 0 &&
            pointerMapper.TryMap(mouse.X, mouse.Y, viewportX, viewportY, viewportWidth, viewportHeight, out var column, out var row))
        {
            var click = view.PressClick(canvas, column, row, context);
            if (click?.PartyIndex is { } member)
            {
                session.NoteMenuInput();
                ClickMember(session, member);
                return;
            }
            answer = click?.Value;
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
        if (kind == Kind.Slots)
        {
            var slot = CampSlotMenu.Answer(chosen, view.Menu.ExtendedKey, out var leave);
            if (slot is null && !leave)
            {
                // Any other extended key asks again (saveload.pas:762-765, DKK 855-860).
                CampSlotMenu.OpenSave(view!, canvas);
                return;
            }
            Close();
            session.ChooseSaveSlot(slot);
            return;
        }
        if (kind == Kind.YesNo)
        {
            if (view.Menu.ExtendedKey)
            {
                // YesNoMenu asks again on Escape or an arrow (menucore.pas:742-752).
                view.OpenYesNo(canvas, session.SharedQuestion!.Value.Query, session.SharedQuestion.Value.Default);
                return;
            }
            Close();
            session.ChooseYesNo(chosen == 0);
            return;
        }
        if (kind == Kind.Commands)
        {
            if (commandMenu!.Answer(canvas, chosen, view.Menu.ExtendedKey) is { } word)
            {
                Close();
                session.ChooseCommandWord((int)word);
            }
            return;
        }
        if (kind == Kind.Magic)
        {
            if (magicMenu!.Answer(canvas, chosen, view.Menu.ExtendedKey) is { } magicWord)
            {
                Close();
                session.ChooseMagicWord((int)magicWord);
            }
            return;
        }
        switch (menu!.Answer(canvas, chosen, view.Menu.ExtendedKey))
        {
            case CampAlterOutcome.Exit:
                Close();
                session.LeaveAlter();
                break;
            case CampAlterOutcome.Quit:
                Close();
                session.QuitFromDrop();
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
