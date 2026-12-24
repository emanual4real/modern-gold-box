using ModernGoldBox.Presentation.Menus;

namespace ModernGoldBox.Presentation;

/// <summary>What a key or click did in the <see cref="PartyTargetPrompt"/>.</summary>
public enum PartyTargetAnswer
{
    /// <summary>Nothing that ends the prompt or moves the cursor.</summary>
    None,

    /// <summary>The highlighted member was chosen.</summary>
    Select,

    /// <summary>Escape: the choice is given up.</summary>
    Cancel,

    /// <summary>Up: the highlight goes to the member before.</summary>
    Previous,

    /// <summary>Down: the highlight goes to the member after.</summary>
    Next,
}

/// <summary>
/// "Whom?" on the bottom line (DKK viewchar.pas ItemTradeMenu 682-703, charhlp.pas:1685-1713): a query and the word Select; Down and Up move the
/// highlight over the party roster, which the host draws, and Escape gives the choice up. Any other extended key asks again.
/// </summary>
public sealed class PartyTargetPrompt
{
    private const byte Escape = 27;
    private const byte Up = 72;
    private const byte Down = 80;
    private readonly HorizontalMenuView view;
    private readonly MenuClickContext context = new() { Interface = InterfaceState.MainMenu };
    private string query = string.Empty;

    public PartyTargetPrompt(CanvasText text)
    {
        ArgumentNullException.ThrowIfNull(text);
        view = new HorizontalMenuView(text, new HorizontalMenu()) { LabelColor = 13, ItemColor = 10, HighlightColor = 15 };
    }

    public bool IsOpen => view.IsOpen;

    /// <summary>The query the prompt is open with.</summary>
    public string Query => query;

    public void Open(IndexedCanvas canvas, string question)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        query = question;
        view.Menu.EnableChoices(1);
        view.Menu.SelectedChoice = 1;
        view.Open(canvas, question + " ", "Select", true);
    }

    public PartyTargetAnswer PressKey(IndexedCanvas canvas, char key, bool extended) =>
        Answer(canvas, view.PressKey(canvas, key, extended), view.Menu.ExtendedKey);

    public PartyTargetAnswer PressClick(IndexedCanvas canvas, int column, int row)
    {
        var click = view.PressClick(canvas, column, row, context);
        return click is { } value ? Answer(canvas, value.Value, value.Extended) : PartyTargetAnswer.None;
    }

    private PartyTargetAnswer Answer(IndexedCanvas canvas, byte? answer, bool extended)
    {
        if (answer is not { } code)
        {
            return PartyTargetAnswer.None;
        }
        if (!extended)
        {
            return PartyTargetAnswer.Select;
        }
        if (code == Escape)
        {
            return PartyTargetAnswer.Cancel;
        }
        Open(canvas, query);
        return code switch
        {
            Down => PartyTargetAnswer.Next,
            Up => PartyTargetAnswer.Previous,
            _ => PartyTargetAnswer.None,
        };
    }
}
