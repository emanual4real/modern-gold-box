using DeathKnightsOfKrynn.Core.Input;
using DeathKnightsOfKrynn.Formats.Scripting;
using ModernGoldBox.Presentation;

namespace DeathKnightsOfKrynn.Presentation;

/// <summary>
/// Plays what a script asks for on the screen, a step at a time (eclvm.pas, DKK): the text in the message window (EclPrint and
/// EclPrintReturn), the "press any key" at the bottom of a full window, the continue prompt, yes and no, the horizontal and vertical
/// menus, a typed string or number, the journal entry and the delay. The machine's events are pulled one at a time; the player stops at
/// each one that waits for the player and goes on when the key, click or time it waits for comes.
/// </summary>
// Unimplemented: the portrait animation of the continue prompt and the menus (the animate flag of MenuHorizontalCharacterSelect, eclmenu.pas:
// 762-785), and the selection of another party member by an arrow key while the wilderness is on (eclmenu.pas:777-782), which need the
// portraits (A5) and the character screens (D2). Events that are not text or prompts go to the host's handler.
public sealed class ScriptPlayer
{
    private const byte Black = 0;
    private const byte LightGreen = 10;
    private const int WindowLeft = 1;
    private const int WindowTop = 17;
    private const int WindowRight = 38;
    private const int WindowBottom = 22;
    private const byte Escape = 27;
    private const int DelayMilliseconds = 600;

    private enum Wait
    {
        None,
        Page,
        Continue,
        YesNo,
        HorizontalMenu,
        VerticalMenu,
        InputString,
        InputNumber,
        Delay,
        Reveal,
        Host,
    }

    private readonly CanvasText text;
    private readonly MessageWindow window;
    private readonly HorizontalMenuView horizontal;
    private readonly VerticalMenuView vertical;
    private readonly StringPrompt stringPrompt;
    private readonly NumberPrompt numberPrompt;
    private readonly MenuClickContext click = new() { Interface = InterfaceState.View3D };
    private IEnumerator<ScriptEvent>? events;
    private ScriptEvent? current;
    private Wait wait;
    private bool afterPageIsContinue;
    private int shortcutCount;
    private bool enterOk;
    private double delayRemaining;
    private string selectMenu = "";

    public ScriptPlayer(CanvasText text)
    {
        this.text = text ?? throw new ArgumentNullException(nameof(text));
        window = new MessageWindow(text);
        horizontal = new HorizontalMenuView(text, new HorizontalMenu());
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

    /// <summary>The message window's cursor (GDVars.currentColumn and currentRow).</summary>
    public MessageWindow Window => window;

    /// <summary>Starts a script run: the events are pulled, and shown, until one waits.</summary>
    public void Start(IndexedCanvas canvas, IEnumerable<ScriptEvent> script)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(script);
        events?.Dispose();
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
    }

    /// <summary>A key (<paramref name="extended"/> after a #0 prefix).</summary>
    public void PressKey(IndexedCanvas canvas, char key, bool extended)
    {
        switch (wait)
        {
            case Wait.Page:
                PageKey(canvas);
                break;
            case Wait.Continue or Wait.YesNo or Wait.HorizontalMenu:
                if (horizontal.PressKey(canvas, key, extended) is { } answer)
                {
                    Answered(canvas, answer);
                }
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
            case Wait.Page:
                PageKey(canvas);
                break;
            case Wait.Continue or Wait.YesNo or Wait.HorizontalMenu:
                if (horizontal.PressClick(canvas, column, row, click) is { } answer)
                {
                    Answered(canvas, answer.Value);
                }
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
                AfterWrite(canvas);
            }
            return;
        }
        if (wait == Wait.Delay)
        {
            delayRemaining -= elapsedMilliseconds;
            if (delayRemaining <= 0)
            {
                Done(canvas);
            }
        }
    }

    private void Done(IndexedCanvas canvas)
    {
        wait = Wait.None;
        Run(canvas);
    }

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
        switch (item)
        {
            case TextEvent print:
                // eclvm.pas:EclPrint (560-577): $12 starts the window again from its corner, $11 goes on from the cursor.
                BottomClear = false;
                if (print.NewPage)
                {
                    window.Row = WindowTop;
                    window.Column = WindowLeft;
                }
                PrintText(canvas, print.Text, clearFirst: print.NewPage);
                break;
            case NewLineEvent:
                // eclvm.pas:EclPrintReturn (1259-1270).
                window.Column = WindowLeft;
                window.Row++;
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

    private void PrintText(IndexedCanvas canvas, string message, bool clearFirst)
    {
        window.Print(canvas, WindowLeft, WindowTop, WindowRight, WindowBottom, LightGreen, Black, clearFirst, message);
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

    // The page has been written: wait for a key if more follows, or go on.
    private void AfterWrite(IndexedCanvas canvas)
    {
        if (window.IsWaiting)
        {
            wait = Wait.Page;
            return;
        }
        wait = Wait.None;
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
        OpenSelect(canvas, ScriptMenuText.PressToContinue, enterAllowed: true);
        wait = Wait.Continue;
    }

    // eclmenu.pas:MenuHorizontalCharacterSelect (762-785): the words from MenuToOptions, ordinals 0..count-1 offered.
    private void OpenSelect(IndexedCanvas canvas, string menuText, bool enterAllowed)
    {
        var (menu, _, count) = ScriptMenuText.MenuToOptions(menuText);
        shortcutCount = count;
        enterOk = enterAllowed;
        horizontal.Menu.EnableChoices((byte)Math.Max(0, count - 1));
        horizontal.Open(canvas, string.Empty, menu, allowExitKeys: true);
        selectMenu = menuText;
    }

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
        OpenSelect(canvas, words, enterAllowed: false);
        wait = Wait.HorizontalMenu;
    }

    // eclvm.pas:EclVMenu (745-798) and eclmenu.pas:EclVerticalMenu (787-800).
    private void StartVerticalMenu(IndexedCanvas canvas, MenuEvent menu)
    {
        BottomClear = false;
        window.Column = WindowLeft;
        window.Row = WindowTop;
        window.Print(canvas, WindowLeft, WindowTop, WindowRight, WindowBottom, LightGreen, Black, true, menu.Prompt);
        horizontal.Menu.SelectedChoice = 1;
        horizontal.Menu.EnableChoices(1);
        var rows = menu.Options.Select(option => new VerticalMenuRow(option)).ToArray();
        var firstRow = Math.Min(window.Row + 1, WindowBottom);
        var done = vertical.Open(
            canvas,
            string.Empty,
            ScriptMenuText.Select,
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

    private void Answered(IndexedCanvas canvas, byte answer)
    {
        switch (wait)
        {
            case Wait.YesNo:
                // YesNoMenu asks again for anything but 0 and 1 (menucore.pas:1002-1003).
                if (answer >= 2)
                {
                    horizontal.OpenYesNo(canvas, string.Empty, 0);
                    return;
                }
                ((YesNoEvent)current!).Yes = answer == 0;
                break;
            case Wait.Continue or Wait.HorizontalMenu:
                if (!(answer < shortcutCount || answer == Escape && enterOk))
                {
                    // MenuHorizontalCharacterSelect repeats (eclmenu.pas:784).
                    OpenSelect(canvas, selectMenu, enterOk);
                    return;
                }
                if (wait == Wait.HorizontalMenu)
                {
                    ((MenuEvent)current!).Choice = answer == Escape ? 0 : answer;
                    // eclvm.pas:849: ClearRect(0, 24, 39, 24).
                    CanvasText.ClearRect(canvas, 0, 24, 39, 24);
                }
                else
                {
                    // MenuCore.ClearBottomLine.
                    text.PrintSpaces(canvas, 0, 24, Black, 40);
                }
                break;
        }
        Done(canvas);
    }
}
