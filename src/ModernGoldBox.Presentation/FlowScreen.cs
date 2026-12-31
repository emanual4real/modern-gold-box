using ModernGoldBox.Presentation.Menus;

namespace ModernGoldBox.Presentation;

/// <summary>A screen that takes the input while it is up.</summary>
public interface IModalScreen
{
    /// <summary>True while the screen waits on a key, a click or time; false once it waits on its host or is over.</summary>
    bool TakesInput { get; }

    void PressKey(IndexedCanvas canvas, char key, bool extendedKey);

    /// <summary>A click at a character cell.</summary>
    void PressClick(IndexedCanvas canvas, int column, int row);

    /// <summary>Time passes: a message's pause runs out.</summary>
    void Advance(IndexedCanvas canvas, double elapsedMilliseconds);
}

/// <summary>
/// The base of a screen written as its Pascal procedure reads: an iterator that yields where the source waits and is resumed by the
/// answer.
/// </summary>
public abstract class FlowScreen(CanvasText text, InterfaceState interfaceState) : IModalScreen
{
    private const byte LightGreen = 10;
    private const int MessageRow = 24;

    private enum Wait
    {
        None,
        Row,
        Question,
        Message,
        Host,
        List,
        Line,
        Key,
        Icon,
    }

    private IEnumerator<bool>? flow;
    private Wait wait;
    private double messageLeft;
    private VerticalMenuView? list;
    private StringPrompt? line;
    private IconEditor? icons;

    protected CanvasText Text { get; } = text;

    protected HorizontalMenuView Menu { get; } = new(text, new HorizontalMenu());

    /// <summary>The last menu's answer: a word's ordinal, or an extended key's code when <see cref="Extended"/>.</summary>
    protected byte Answer { get; private set; }

    protected bool Extended { get; private set; }

    /// <summary>The last list's answer.</summary>
    protected VerticalMenuResult? ListResult { get; private set; }

    /// <summary>The last typed line, in upper case.</summary>
    protected string Typed { get; private set; } = "";

    /// <summary>The last key taken by <see cref="WaitForKey"/>.</summary>
    protected (char Character, bool Extended) Key { get; private set; }

    /// <summary>The party member the last click on a menu chose, when the click was on the party panel.</summary>
    protected int? ClickedMember { get; private set; }

    /// <summary>The last menu answer was a click on the Modify Character sheet.</summary>
    protected bool ClickedModify { get; private set; }

    /// <summary>The field of that sheet clicked, or null when the click was beside the fields.</summary>
    protected int? ClickedModifyRow { get; private set; }

    /// <summary>The key a click stands for while <see cref="WaitForKey"/> waits, or null when clicks are ignored then.</summary>
    protected virtual char? ClickKey => null;

    /// <summary>What a click is tested against; a screen with a party panel adds its place.</summary>
    protected virtual MenuClickContext ClickContext() => new() { Interface = interfaceState };

    /// <summary>What the player settled on in the icon editor.</summary>
    protected IconLook? Look { get; private set; }

    /// <summary>True while the screen reads typed characters, which a host may take from another source than its menu keys.</summary>
    public bool TakesText => wait is Wait.Line or Wait.Key;

    /// <summary>True from <see cref="Open"/> until the screen is over.</summary>
    public bool IsOpen => flow is not null;

    public bool TakesInput => wait is not (Wait.None or Wait.Host);

    protected bool WaitsOnHost => wait == Wait.Host;

    public void Open(IndexedCanvas canvas)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        flow = Run(canvas).GetEnumerator();
        Resume();
    }

    /// <summary>The host has done what the screen asked for.</summary>
    public void Continue()
    {
        if (wait == Wait.Host)
        {
            Resume();
        }
    }

    public virtual void PressKey(IndexedCanvas canvas, char key, bool extendedKey)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        switch (wait)
        {
            case Wait.Row or Wait.Question when Menu.PressKey(canvas, key, extendedKey) is { } value:
                ClickedMember = null;
                ClickedModify = false;
                Answered(value, Menu.Menu.ExtendedKey);
                break;
            case Wait.List when list!.PressKey(canvas, key, extendedKey) is { } picked:
                ListResult = picked;
                Resume();
                break;
            case Wait.Line when line!.PressKey(canvas, key, extendedKey) is { } typed:
                Typed = typed;
                Resume();
                break;
            case Wait.Key:
                Key = (key, extendedKey);
                Resume();
                break;
            case Wait.Icon when icons!.PressKey(canvas, key, extendedKey) is { } look:
                Look = look;
                Resume();
                break;
        }
    }

    public void PressClick(IndexedCanvas canvas, int column, int row)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        var context = ClickContext();
        if (wait == Wait.List)
        {
            if (list!.PressClick(canvas, column, row, context) is { } picked)
            {
                ListResult = picked;
                Resume();
            }
            return;
        }
        if (wait == Wait.Icon)
        {
            if (icons!.PressClick(canvas, column, row, context) is { } look)
            {
                Look = look;
                Resume();
            }
            return;
        }
        if (wait == Wait.Key && ClickKey is { } clicked)
        {
            Key = (clicked, false);
            Resume();
            return;
        }
        if (wait is not (Wait.Row or Wait.Question) || Menu.PressClick(canvas, column, row, context) is not { } click)
        {
            return;
        }
        // A question takes Yes or No only.
        if (wait == Wait.Question && click.Extended)
        {
            return;
        }
        ClickedMember = click.PartyIndex;
        ClickedModify = click.Modify;
        ClickedModifyRow = click.ModifyRow;
        Answered(click.Value, click.Extended);
    }

    public void Advance(IndexedCanvas canvas, double elapsedMilliseconds)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        if (wait != Wait.Message)
        {
            return;
        }
        messageLeft -= elapsedMilliseconds;
        if (messageLeft <= 0)
        {
            Resume();
        }
    }

    /// <summary>The procedure; it yields after each of the WaitFor methods.</summary>
    protected abstract IEnumerable<bool> Run(IndexedCanvas canvas);

    /// <summary>Waits for the answer of the menu just opened.</summary>
    protected bool WaitForRow()
    {
        wait = Wait.Row;
        return true;
    }

    /// <summary>Waits for Yes or No to the question just opened.</summary>
    protected bool WaitForQuestion()
    {
        wait = Wait.Question;
        return true;
    }

    /// <summary>Waits for the answer of the list just opened.</summary>
    protected bool WaitForList(VerticalMenuView view)
    {
        list = view;
        wait = Wait.List;
        return true;
    }

    /// <summary>Waits for the line just begun.</summary>
    protected bool WaitForLine(StringPrompt prompt)
    {
        line = prompt;
        wait = Wait.Line;
        return true;
    }

    /// <summary>Waits for any key.</summary>
    protected bool WaitForKey()
    {
        wait = Wait.Key;
        return true;
    }

    /// <summary>Waits for the icon editor just begun.</summary>
    protected bool WaitForIcon(IconEditor editor)
    {
        icons = editor;
        wait = Wait.Icon;
        return true;
    }

    protected bool WaitForHost()
    {
        wait = Wait.Host;
        return true;
    }

    // charhlp.pas:PrintBottomLine: light green on the message row, then a pause; the line is cleared when it ends.
    protected IEnumerable<bool> BottomLine(IndexedCanvas canvas, string message, double milliseconds)
    {
        CanvasText.ClearRect(canvas, 0, MessageRow, 39, MessageRow);
        Text.DisplayString(canvas, 0, MessageRow, LightGreen, 0, message);
        messageLeft = milliseconds;
        wait = Wait.Message;
        yield return true;
        CanvasText.ClearRect(canvas, 0, MessageRow, 39, MessageRow);
    }

    private void Answered(byte value, bool extendedKey)
    {
        Answer = value;
        Extended = extendedKey;
        Resume();
    }

    private void Resume()
    {
        wait = Wait.None;
        if (flow is not null && !flow.MoveNext())
        {
            flow = null;
            wait = Wait.None;
        }
    }
}
