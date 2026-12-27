using ModernGoldBox.Presentation;

namespace ChampionsOfKrynn.Presentation.MainMenu;

/// <summary>
/// A shared screen the party menu has opened (training, the knight's petition). Like View Character it draws on a canvas, which the
/// host supplies with the font at <see cref="Open"/>, and then takes the keys, clicks and time until it is over.
/// </summary>
public sealed class PartyScreenSession
{
    private readonly Func<CanvasText, IndexedCanvas, FlowScreen> create;
    private readonly Action<FlowScreen> ended;
    private FlowScreen? screen;
    private IndexedCanvas? canvas;
    private bool over;

    internal PartyScreenSession(Func<CanvasText, IndexedCanvas, FlowScreen> create, Action<FlowScreen> ended)
    {
        this.create = create;
        this.ended = ended;
    }

    /// <summary>Draws the screen on <paramref name="target"/>; a second call does nothing.</summary>
    public void Open(CanvasText text, IndexedCanvas target)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(target);
        if (screen is not null)
        {
            return;
        }
        canvas = target;
        CanvasText.ClearRect(target, 0, 0, 39, 24);
        screen = create(text, target);
        screen.Open(target);
        Check();
    }

    public void PressKey(char key, bool extended)
    {
        if (screen is null || over)
        {
            return;
        }
        screen.PressKey(canvas!, key, extended);
        Check();
    }

    public void PressClick(int column, int row)
    {
        if (screen is null || over)
        {
            return;
        }
        screen.PressClick(canvas!, column, row);
        Check();
    }

    public void Advance(double elapsedMilliseconds)
    {
        if (screen is null || over)
        {
            return;
        }
        screen.Advance(canvas!, elapsedMilliseconds);
        Check();
    }

    private void Check()
    {
        if (screen!.TakesInput)
        {
            return;
        }
        over = true;
        CanvasText.ClearRect(canvas!, 0, 0, 39, 24);
        ended(screen);
    }
}
