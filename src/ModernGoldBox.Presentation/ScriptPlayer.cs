using ModernGoldBox.Presentation.Menus;
using ModernGoldBox.Scripting;

namespace ModernGoldBox.Presentation;

/// <summary>
/// Plays what a script asks for on the screen, a step at a time (DKK eclvm.pas): the text in the message window (EclPrint and
/// EclPrintReturn), the "press any key" at the bottom of a full window, the continue prompt, yes and no, the horizontal and vertical
/// menus, a typed string or number, the journal entry and the delay. The machine's events are pulled one at a time; the player stops at
/// each one that waits for the player and goes on when the key, click or time it waits for comes.
/// </summary>
// The picture animation of the continue prompt and the menus (eclmenu.pas:762-785) is the host's, told by AnimatesPicture. Events that are not text or prompts go to the host's handler.
public sealed class ScriptPlayer
{
    /// <summary>The continue prompt's menu (DKK gdconsts.pas:pressToContinueMenu, 406).</summary>
    public const string PressToContinue = "~Press button or enter to continue";

    private const byte Black = 0;
    private const byte LightGreen = 10;
    private const byte LightMagenta = 13;
    private const byte White = 15;
    private const int WindowLeft = 1;
    private const int WindowTop = 17;
    private const int WindowRight = 38;
    private const int WindowBottom = 22;
    private const byte Escape = 27;
    private const int DelayMilliseconds = 600;
    private const int PartyKilledMilliseconds = 3000;

    // gdconsts.pas:partyDestroyed and partyKilledText.
    private const string PartyDestroyed = "the monsters rejoice for the party has been destroyed";
    private const string PartyKilled = "The entire party is killed!";
    // DKK gdconsts.pas:selectMenuText (1187).
    private const string SelectHeading = "Select";
    private const string PressButtonOrEnter = "Press button or enter to continue";

    private enum Wait
    {
        None,
        Page, FullWindow,
        Continue,
        YesNo,
        HorizontalMenu,
        VerticalMenu,
        InputString,
        InputNumber,
        Delay,
        Reveal,
        Host,
        Who,
        AnyKey,
    }

    private readonly CanvasText text;
    private readonly MessageWindow window;
    private readonly HorizontalMenuView horizontal;
    private readonly ScriptMenuSelect select;
    private readonly VerticalMenuView vertical;
    private readonly StringPrompt stringPrompt;
    private readonly NumberPrompt numberPrompt;
    private readonly MenuClickContext click = new() { Interface = InterfaceState.View3D };
    private IEnumerator<ScriptEvent>? events;
    private ScriptEvent? current;
    private Wait wait;
    private bool afterPageIsContinue;
    private double delayRemaining;

    public ScriptPlayer(CanvasText text)
    {
        this.text = text ?? throw new ArgumentNullException(nameof(text));
        window = new MessageWindow(text);
        horizontal = new HorizontalMenuView(text, new HorizontalMenu());
        select = new ScriptMenuSelect(horizontal);
        vertical = new VerticalMenuView(text, horizontal, click);
        stringPrompt = new StringPrompt(text);
        numberPrompt = new NumberPrompt(text);
    }

    /// <summary>The event that is not text or a prompt: a picture, a wall set, a fight, a command. The host acts on it.</summary>
    public Action<ScriptEvent>? Other { get; set; }

    /// <summary>A script stopped at a command that is not ported; the host may say so.</summary>
    public Action<string>? Failed { get; set; }

    /// <summary>GDVars.bottomClear: false after a script wrote in the message window, until the map menu clears it (explore.pas:213).</summary>
    public bool BottomClear { get; set; } = true;

    /// <summary>True while a script is running or waiting.</summary>
    public bool Active => events is not null;

    /// <summary>A typed string or number is being read, so the host passes characters rather than menu keys.</summary>
    public bool TakesText => wait is Wait.InputString or Wait.InputNumber;

    /// <summary>
    /// True while a script menu or a continue prompt waits, which play a picture that is up (DKK eclvm.pas:836-841, 1097-1098,
    /// 1554-1555; the host knows whether one is, GDVars.eclGraphics).
    /// </summary>
    public bool AnimatesPicture => Active && wait is Wait.Continue or Wait.HorizontalMenu;

    /// <summary>The message window's cursor (GDVars.currentColumn and currentRow).</summary>
    public MessageWindow Window => window;

    /// <summary>Starts a script run: the events are pulled, and shown, until one waits.</summary>
    public void Start(IndexedCanvas canvas, IEnumerable<ScriptEvent> script)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(script);
        events?.Dispose();
        DropWriting();
        events = script.GetEnumerator();
        wait = Wait.None;
        Run(canvas);
    }

    /// <summary>The host takes over (a shop, temple or vault screen): the script waits until <see cref="Release"/>.</summary>
    public void Hold() => wait = Wait.Host;

    /// <summary>The host's screen is done: the script goes on.</summary>
    public void Release(IndexedCanvas canvas)
    {
        if (wait == Wait.Host)
        {
            Done(canvas);
        }
    }

    /// <summary>Stops the script run, as when another game is loaded.</summary>
    public void Cancel()
    {
        events?.Dispose();
        events = null;
        wait = Wait.None;
        destroyed = null;
        DropWriting();
    }

    // The text still being written belongs to the script that is stopped, as does the menu that was to follow it.
    private void DropWriting()
    {
        window.Discard();
        menuAfterPrompt = null;
    }

    /// <summary>A key (<paramref name="extended"/> after a #0 prefix).</summary>
    public void PressKey(IndexedCanvas canvas, char key, bool extended)
    {
        switch (wait)
        {
            case Wait.AnyKey:
                Done(canvas);
                break;
            case Wait.FullWindow:
                FullWindowKey(canvas);
                break;
            case Wait.Page:
                PageKey(canvas);
                break;
            case Wait.YesNo:
                if (horizontal.PressKey(canvas, key, extended) is { } answer)
                {
                    Answered(canvas, answer);
                }
                break;
            case Wait.Continue or Wait.HorizontalMenu or Wait.Who:
                Selected(canvas, select.PressKey(canvas, key, extended));
                break;
            case Wait.VerticalMenu:
                if (vertical.PressKey(canvas, key, extended) is { } result)
                {
                    VerticalAnswered(canvas, result);
                }
                break;
            case Wait.InputString:
                if (stringPrompt.PressKey(canvas, key, extended) is { } reply)
                {
                    ((InputStringEvent)current!).Reply = reply;
                    Done(canvas);
                }
                break;
            case Wait.InputNumber:
                if (numberPrompt.PressKey(canvas, key, extended) is { } number)
                {
                    ((InputNumberEvent)current!).Value = number;
                    Done(canvas);
                }
                break;
        }
    }

    /// <summary>A click at a character cell: Enter with the mouse flag.</summary>
    public void PressClick(IndexedCanvas canvas, int column, int row)
    {
        switch (wait)
        {
            case Wait.AnyKey:
                Done(canvas);
                break;
            case Wait.FullWindow:
                FullWindowKey(canvas);
                break;
            case Wait.Page:
                PageKey(canvas);
                break;
            case Wait.YesNo:
                if (horizontal.PressClick(canvas, column, row, click) is { } answer)
                {
                    Answered(canvas, answer.Value);
                }
                break;
            case Wait.Continue or Wait.HorizontalMenu or Wait.Who:
                Selected(canvas, select.PressClick(canvas, column, row, PartyClicks()));
                break;
            case Wait.VerticalMenu:
                if (vertical.PressClick(canvas, column, row, click) is { } result)
                {
                    VerticalAnswered(canvas, result);
                }
                break;
        }
    }

    /// <summary>GDVars.textDelay: each character of a story text is followed by a pause of this x 3 milliseconds (textrend.pas:323).</summary>
    public byte TextDelay
    {
        get => (byte)(window.CharacterDelayMilliseconds / 3);
        set => window.CharacterDelayMilliseconds = value * 3;
    }

    /// <summary>The script waits the given time (textrend.pas:PauseOnly).</summary>
    public void Pause(double milliseconds)
    {
        delayRemaining = milliseconds;
        wait = Wait.Delay;
    }

    /// <summary>Time passes: the delay of a script runs out.</summary>
    public void Advance(IndexedCanvas canvas, double elapsedMilliseconds)
    {
        if (wait == Wait.Reveal)
        {
            window.Advance(canvas, elapsedMilliseconds);
            if (!window.IsRevealing)
            {
                if (destroyed is null)
                {
                    AfterWrite(canvas);
                }
                else
                {
                    PartyDestroyedWritten(canvas);
                }
            }
            return;
        }
        if (wait == Wait.Delay)
        {
            delayRemaining -= elapsedMilliseconds;
            if (delayRemaining <= 0)
            {
                if (destroyed is null)
                {
                    Done(canvas);
                }
                else
                {
                    PromptAnyKey(canvas);
                }
            }
        }
    }

    private void Done(IndexedCanvas canvas)
    {
        wait = Wait.None;
        Run(canvas);
    }

    // True from a continue prompt being answered until the script writes text again.
    private bool continuedSinceText;

    private void Run(IndexedCanvas canvas)
    {
        while (events is not null && wait == Wait.None)
        {
            try
            {
                if (!events.MoveNext())
                {
                    events.Dispose();
                    events = null;
                    if (continuedSinceText && !BottomClear)
                    {
                        // PORT DEFECT (unverified): no Pascal line clears the message window when a script ends after a continue prompt; the
                        // source clears it only once the next map-menu key returns (explore.pas:213). The user reports that the original
                        // shows it cleared at once (Gluten's last page, script 83 on disk 3), so the port clears it here.
                        CanvasText.ClearRect(canvas, WindowLeft, WindowTop, WindowRight, WindowBottom);
                        BottomClear = true;
                    }
                    continuedSinceText = false;
                    return;
                }
            }
            catch (NotSupportedException exception)
            {
                events.Dispose();
                events = null;
                Failed?.Invoke(exception.Message);
                return;
            }
            current = events.Current;
            Handle(canvas, current);
        }
    }

    private void Handle(IndexedCanvas canvas, ScriptEvent item)
    {
        if (item.CursorHome)
        {
            // eclvm.pas:EclExit (DKK 244-245): the window keeps its text, and the next is written from its corner.
            window.Column = WindowLeft;
            window.Row = WindowTop;
        }
        switch (item)
        {
            case TextEvent print:
                continuedSinceText = false;
                // eclvm.pas:EclPrint (560-577): $12 starts the window again from its corner, $11 goes on from the cursor.
                BottomClear = false;
                if (print.NewPage)
                {
                    window.Row = WindowTop;
                    window.Column = WindowLeft;
                }
                if (print.Damage)
                {
                    // eclmenu.pas:EclInflictDamage (908-921), and PoR OVL07.PAS (1095-1103): with the window full, a key is waited for on
                    // the bottom row (textrend.pas:DisplayAndPause, any key) before the window is cleared.
                    if (window.Row > WindowBottom)
                    {
                        text.PrintSpaces(canvas, 0, MessageWindow.MessageRow, Black, CanvasText.Columns);
                        text.DisplayString(canvas, 0, MessageWindow.MessageRow, White, Black, WindowFullPrompt);
                        wait = Wait.FullWindow;
                        break;
                    }
                    PrintDamage(canvas, print.Text, clearFirst: false);
                    break;
                }
                PrintText(canvas, print.Text, clearFirst: print.NewPage);
                break;
            case WhoEvent who:
                // eclvm.pas:EclWho (1294-1296): the window is cleared, then CharHlp.SelectChar(prompt, False, 0, current character).
                CanvasText.ClearRect(canvas, WindowLeft, WindowTop, WindowRight, WindowBottom);
                whoPrompt = who.Prompt + " ";
                OpenWho(canvas);
                wait = Wait.Who;
                break;
            case NewLineEvent:
                // eclvm.pas:EclPrintReturn (1259-1270).
                window.Column = WindowLeft;
                window.Row++;
                break;
            case PartyDestroyedEvent party:
                ShowPartyDestroyed(canvas, party);
                break;
            case ContinueEvent:
                StartContinue(canvas);
                break;
            case JournalEntryEvent journal:
                // eclvm.pas:EclJournalEntry (1542-1556).
                BottomClear = false;
                window.Row = WindowTop;
                window.Column = WindowLeft;
                afterPageIsContinue = true;
                PrintText(canvas, journal.Text, clearFirst: true);
                break;
            case YesNoEvent:
                // eclvm.pas:EclYesNo (1102-1110): YesNoMenu('', yesKey) with yesKey 0.
                horizontal.OpenYesNo(canvas, string.Empty, 0);
                wait = Wait.YesNo;
                break;
            case MenuEvent { Vertical: false } menu:
                StartHorizontalMenu(canvas, menu);
                break;
            case MenuEvent menu:
                StartVerticalMenu(canvas, menu);
                break;
            case InputStringEvent:
                // eclvm.pas:EclInputString (547-558): ReadString('', LightGreen, Black, 40).
                stringPrompt.Begin(canvas, string.Empty, LightGreen, Black, 40);
                wait = Wait.InputString;
                break;
            case InputNumberEvent:
                // eclvm.pas:EclInputNumber (535-545).
                numberPrompt.Begin(canvas, string.Empty, LightGreen, Black);
                wait = Wait.InputNumber;
                break;
            case CommandEvent { Opcode: 0x3A }:
                // eclvm.pas:EclDelay (1143-1147): Delay(600).
                delayRemaining = DelayMilliseconds;
                wait = Wait.Delay;
                break;
            default:
                Other?.Invoke(item);
                break;
        }
    }

    private const string WindowFullPrompt = "press <enter>/<return> to continue";

    // eclmenu.pas:920-921: white, with the cursor at the right edge so the text starts a new line (its leading spaces are skipped there).
    private void PrintDamage(IndexedCanvas canvas, string message, bool clearFirst)
    {
        if (clearFirst)
        {
            window.Row = WindowTop;
        }
        window.Column = WindowRight;
        PrintText(canvas, message, clearFirst, White);
    }

    // The key that answers a full window: the waiting damage line starts the window again.
    private void FullWindowKey(IndexedCanvas canvas)
    {
        wait = Wait.None;
        PrintDamage(canvas, ((TextEvent)current!).Text, clearFirst: true);
        if (wait == Wait.None)
        {
            Run(canvas);
        }
    }

    /// <summary>The cell the next text goes to, for a host that draws in the script's place.</summary>
    public (int Column, int Row) Cursor
    {
        get => (window.Column, window.Row);
        set => (window.Column, window.Row) = value;
    }

    private void PrintText(IndexedCanvas canvas, string message, bool clearFirst, byte color = LightGreen)
    {
        window.Print(canvas, WindowLeft, WindowTop, WindowRight, WindowBottom, color, Black, clearFirst, message);
        if (window.IsRevealing)
        {
            wait = Wait.Reveal;
        }
        else if (window.IsWaiting)
        {
            wait = Wait.Page;
        }
        else if (afterPageIsContinue)
        {
            afterPageIsContinue = false;
            StartContinue(canvas);
        }
    }

    private PartyDestroyedEvent? destroyed;

    // postcbt.pas:562-566 and eclvm.pas:1237-1245: Border.DrawWindowFrame(0), which the host draws on the cleared screen, then the message in
    // a window of nearly the whole frame.
    private void ShowPartyDestroyed(IndexedCanvas canvas, PartyDestroyedEvent item)
    {
        canvas.Clear(Black);
        Other?.Invoke(item);
        BottomClear = false;
        destroyed = item;
        var (left, top, right) = item.InCombat ? (2, 5, 37) : (1, 1, 38);
        window.Print(canvas, left, top, right, WindowBottom, LightGreen, Black, true, item.InCombat ? PartyDestroyed : PartyKilled);
        if (window.IsRevealing)
        {
            wait = Wait.Reveal;
            return;
        }
        PartyDestroyedWritten(canvas);
    }

    // eclvm.pas:1242: the DAMAGE screen holds for three seconds before its prompt.
    private void PartyDestroyedWritten(IndexedCanvas canvas)
    {
        if (destroyed is { InCombat: false })
        {
            delayRemaining = PartyKilledMilliseconds;
            wait = Wait.Delay;
            return;
        }
        PromptAnyKey(canvas);
    }

    // textrend.pas:DisplayAndPause (439-447): the bottom row, and any key goes on.
    private void PromptAnyKey(IndexedCanvas canvas)
    {
        var (color, prompt) = destroyed!.InCombat
            ? (LightMagenta, MessageWindow.PressAnyKey)
            : (White, PressButtonOrEnter);
        destroyed = null;
        text.PrintSpaces(canvas, 0, MessageWindow.MessageRow, Black, CanvasText.Columns);
        text.DisplayString(canvas, 0, MessageWindow.MessageRow, color, Black, prompt);
        wait = Wait.AnyKey;
    }

    // The page has been written: wait for a key if more follows, or go on.
    private void AfterWrite(IndexedCanvas canvas)
    {
        if (window.IsWaiting)
        {
            wait = Wait.Page;
            return;
        }
        wait = Wait.None;
        if (menuAfterPrompt is { } menu)
        {
            OpenVerticalChoices(canvas, menu);
            return;
        }
        if (afterPageIsContinue)
        {
            afterPageIsContinue = false;
            StartContinue(canvas);
            return;
        }
        Run(canvas);
    }

    private void PageKey(IndexedCanvas canvas)
    {
        window.Continue(canvas);
        if (window.IsRevealing)
        {
            wait = Wait.Reveal;
            return;
        }
        if (window.IsWaiting)
        {
            return;
        }
        wait = Wait.None;
        if (menuAfterPrompt is { } menu)
        {
            OpenVerticalChoices(canvas, menu);
            return;
        }
        if (afterPageIsContinue)
        {
            afterPageIsContinue = false;
            StartContinue(canvas);
            return;
        }
        Run(canvas);
    }

    // eclvm.pas:EclContinuePrompt (1091-1100): MenuHorizontalCharacterSelect('', pressToContinueMenu, ..., enterOk True, ...).
    private void StartContinue(IndexedCanvas canvas)
    {
        OpenSelect(canvas, PressToContinue, enterAllowed: true);
        wait = Wait.Continue;
    }

    // eclmenu.pas:MenuHorizontalCharacterSelect (762-785).
    private void OpenSelect(IndexedCanvas canvas, string menuText, bool enterAllowed) =>
        select.Open(canvas, string.Empty, menuText, enterAllowed);

    // eclvm.pas:EclHMenu (803-850): the words joined as ~word ~word, the selection reset to 1.
    private void StartHorizontalMenu(IndexedCanvas canvas, MenuEvent menu)
    {
        BottomClear = false;
        if (menu.Prompt.Length != 0)
        {
            PrintText(canvas, menu.Prompt, clearFirst: false);
        }
        horizontal.Menu.SelectedChoice = 1;
        if (menu.Options.Count == 0)
        {
            menu.Choice = 0;
            return;
        }
        var words = string.Join(' ', menu.Options.Select(option => "~" + option));
        select.Open(canvas, menu.Label, words, enterAllowed: false);
        wait = Wait.HorizontalMenu;
    }

    // eclvm.pas:EclVMenu (745-798) and eclmenu.pas:EclVerticalMenu (787-800).
    private void StartVerticalMenu(IndexedCanvas canvas, MenuEvent menu)
    {
        BottomClear = false;
        window.Column = WindowLeft;
        window.Row = WindowTop;
        window.Print(canvas, WindowLeft, WindowTop, WindowRight, WindowBottom, LightGreen, Black, true, menu.Prompt);
        // eclvm.pas:EclVMenu: the prompt is written out before the choices appear.
        if (window.IsRevealing || window.IsWaiting)
        {
            menuAfterPrompt = menu;
            wait = window.IsRevealing ? Wait.Reveal : Wait.Page;
            return;
        }
        OpenVerticalChoices(canvas, menu);
    }

    private MenuEvent? menuAfterPrompt;

    // The choices go under the prompt, from the row after the cursor's.
    private void OpenVerticalChoices(IndexedCanvas canvas, MenuEvent menu)
    {
        menuAfterPrompt = null;
        horizontal.Menu.SelectedChoice = 1;
        horizontal.Menu.EnableChoices(1);
        var rows = menu.Options.Select(option => new VerticalMenuRow(option)).ToArray();
        var firstRow = Math.Min(window.Row + 1, WindowBottom);
        var done = vertical.Open(
            canvas,
            string.Empty,
            SelectHeading,
            rows,
            WindowLeft,
            firstRow,
            WindowRight,
            WindowBottom,
            withExit: false,
            highestChoice: 1,
            top: 0,
            index: 0,
            redraw: true);
        wait = Wait.VerticalMenu;
        if (done is not null)
        {
            VerticalAnswered(canvas, done);
        }
    }

    private void VerticalAnswered(IndexedCanvas canvas, VerticalMenuResult result)
    {
        _ = result;
        // eclvm.pas:793-796: the choice is the cursor's row, also after Escape; then the window is cleared.
        ((MenuEvent)current!).Choice = vertical.Index;
        CanvasText.ClearRect(canvas, WindowLeft, WindowTop, WindowRight, WindowBottom);
        Done(canvas);
    }

    private string whoPrompt = string.Empty;

    /// <summary>Moves the current party member for a WHO prompt: the key is 72 (Up) or 80 (Down), as viewchar.pas:SelectAdjacentCharacter takes it.</summary>
    public Action<byte>? SelectAdjacent { get; set; }

    /// <summary>The party list's size and current member, for a click on it; unset, the list takes no clicks.</summary>
    public Func<(int Count, int Current)>? PartyList { get; set; }

    /// <summary>Makes the clicked member, from 0, the current one.</summary>
    public Action<int>? SelectMember { get; set; }

    // The party list is at columns 17 to 38 from row 4, a row to a member (charhlp.pas:530-533, DKK).
    private MenuClickContext PartyClicks()
    {
        var context = new MenuClickContext { Interface = InterfaceState.View3D };
        if (PartyList?.Invoke() is { } party)
        {
            context.PartyCount = party.Count;
            context.CurrentIndex = party.Current;
            context.PartyPanel = (17, 38, 4, 3 + party.Count);
        }
        return context;
    }

    // charhlp.pas:SelectChar (1657-1717): the menu 'Select' (allowNil False) under the prompt.
    private void OpenWho(IndexedCanvas canvas) =>
        select.Open(canvas, whoPrompt, ScriptMenuSelect.SelectWord, enterAllowed: false);

    // A script menu or the party member prompt: a member key moves the current member, a choice ends the wait.
    private void Selected(IndexedCanvas canvas, ScriptMenuAnswer answer)
    {
        if (answer.MemberKey != 0)
        {
            SelectAdjacent?.Invoke(answer.MemberKey);
        }
        if (answer.Member is { } member)
        {
            SelectMember?.Invoke(member);
        }
        if (answer.Choice is not { } choice)
        {
            return;
        }
        switch (wait)
        {
            case Wait.Who:
                CanvasText.ClearRect(canvas, 0, 24, 39, 24);
                BottomClear = false;
                break;
            case Wait.HorizontalMenu:
                ((MenuEvent)current!).Choice = choice;
                // eclvm.pas:849: ClearRect(0, 24, 39, 24).
                CanvasText.ClearRect(canvas, 0, 24, 39, 24);
                break;
            default:
                // MenuCore.ClearBottomLine.
                text.PrintSpaces(canvas, 0, 24, Black, 40);
                continuedSinceText = true;
                break;
        }
        Done(canvas);
    }

    private void Answered(IndexedCanvas canvas, byte answer)
    {
        // YesNoMenu asks again for anything but 0 and 1 (menucore.pas:1002-1003).
        if (answer >= 2)
        {
            horizontal.OpenYesNo(canvas, string.Empty, 0);
            return;
        }
        ((YesNoEvent)current!).Yes = answer == 0;
        Done(canvas);
    }
}
