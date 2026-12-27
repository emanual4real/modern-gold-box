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
    }

    private IEnumerator<bool>? flow;
    private Wait wait;
    private double messageLeft;

    protected CanvasText Text { get; } = text;

    protected HorizontalMenuView Menu { get; } = new(text, new HorizontalMenu());

    /// <summary>The last menu's answer: a word's ordinal, or an extended key's code when <see cref="Extended"/>.</summary>
    protected byte Answer { get; private set; }

    protected bool Extended { get; private set; }

    /// <summary>True from <see cref="Open"/> until the screen is over.</summary>
    public bool IsOpen => flow is not null;

    public bool TakesInput => wait is Wait.Row or Wait.Question or Wait.Message;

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

    public void PressKey(IndexedCanvas canvas, char key, bool extendedKey)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        if (wait is Wait.Row or Wait.Question && Menu.PressKey(canvas, key, extendedKey) is { } value)
        {
            Answered(value, Menu.Menu.ExtendedKey);
        }
    }

    public void PressClick(IndexedCanvas canvas, int column, int row)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        var context = new MenuClickContext { Interface = interfaceState };
        if (wait is not (Wait.Row or Wait.Question) || Menu.PressClick(canvas, column, row, context) is not { } click)
        {
            return;
        }
        // A question takes Yes or No only.
        if (wait == Wait.Question && click.Extended)
        {
            return;
        }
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
