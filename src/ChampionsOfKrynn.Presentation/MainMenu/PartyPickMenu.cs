using ModernGoldBox.Presentation;
using ModernGoldBox.Presentation.Menus;

namespace ChampionsOfKrynn.Presentation.MainMenu;

/// <summary>What the pick menu answered.</summary>
public enum PartyPickKind
{
    /// <summary>The menu has nothing to report (a key it does not use); it is open again.</summary>
    None,

    /// <summary>Select: the member the roster highlights is chosen.</summary>
    Select,

    /// <summary>Exit or Escape.</summary>
    Exit,

    /// <summary>Up: the highlight goes to the member before, the last from the first.</summary>
    Previous,

    /// <summary>Down: the highlight goes to the member after, the first from the last.</summary>
    Next,

    /// <summary>A click on a member of the roster other than the highlighted one.</summary>
    MoveTo,
}

/// <param name="Index">The roster row of a <see cref="PartyPickKind.MoveTo"/>.</param>
public sealed record PartyPickAnswer(PartyPickKind Kind, int Index = -1);

/// <summary>
/// viewchar.pas:PickCharacter (CoK 1193-1210; DKK 1237-1260) on the shared <see cref="HorizontalMenuView"/>: "Pick Character" with the
/// words Select and Exit on the bottom line, while the party roster above shows the highlighted member. Up and Down move the highlight
/// and a click on a member picks it. It reopens itself after an answer that goes on, as the source's loop does.
/// </summary>
// DECIDED (user, 2026-12-24): the keys and clicks are the shared menu's (menucore.md MC-1 to MC-8) and the party click is DKK's
// (menucore.pas:242-266). An extended key other than Up, Down and Escape does nothing here, as in DKK's SelectAdjacentCharacter
// (viewchar.pas:1112-1140); CoK's SelectPrevNextChar (viewchar.pas:1086-1108) sends any other extended key to the first member.
public sealed class PartyPickMenu
{
    public const string Query = "Pick Character ";
    public const string Words = "Select Exit";
    public const int SelectOrdinal = 0;
    public const int ExitOrdinal = 1;

    /// <summary>The roster's columns and its first row (the party panel the click rules test).</summary>
    public const int PanelLeft = 1;

    public const int PanelRight = 38;
    public const int PanelTop = 4;

    private readonly HorizontalMenuView view;
    private readonly MenuClickContext context = new() { Interface = InterfaceState.MainMenu };
    private int partyCount;

    public PartyPickMenu(CanvasText text)
    {
        ArgumentNullException.ThrowIfNull(text);
        view = new HorizontalMenuView(text, new HorizontalMenu()) { LabelColor = 13, ItemColor = 10, HighlightColor = 15 };
    }

    public bool IsOpen => view.IsOpen;

    /// <summary>Opens the menu for a party of <paramref name="count"/> members, the one at <paramref name="current"/> highlighted.</summary>
    public void Open(IndexedCanvas canvas, int count, int current)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        partyCount = count;
        context.PartyCount = count;
        context.CurrentIndex = current;
        context.PartyPanel = (PanelLeft, PanelRight, PanelTop, PanelTop + count - 1);
        view.Menu.EnableChoices(ExitOrdinal);
        view.Open(canvas, Query, Words, allowExitKeys: true);
    }

    public PartyPickAnswer PressKey(IndexedCanvas canvas, char key, bool extended, int current)
    {
        var answer = view.PressKey(canvas, key, extended);
        return answer is { } value ? Answer(canvas, value, view.Menu.ExtendedKey, null, current) : new PartyPickAnswer(PartyPickKind.None);
    }

    public PartyPickAnswer PressClick(IndexedCanvas canvas, int column, int row, int current)
    {
        context.CurrentIndex = current;
        if (view.PressClick(canvas, column, row, context) is not { } click)
        {
            return new PartyPickAnswer(PartyPickKind.None);
        }
        return Answer(canvas, click.Value, click.Extended, click.PartyIndex, current);
    }

    private PartyPickAnswer Answer(IndexedCanvas canvas, byte value, bool extended, int? partyIndex, int current)
    {
        var kind = extended
            ? value switch
            {
                27 => PartyPickKind.Exit,
                72 when partyIndex is { } => PartyPickKind.MoveTo,
                72 => PartyPickKind.Previous,
                80 => PartyPickKind.Next,
                _ => PartyPickKind.None,
            }
            : value switch
            {
                SelectOrdinal => PartyPickKind.Select,
                ExitOrdinal => PartyPickKind.Exit,
                _ => PartyPickKind.None,
            };
        if (kind is PartyPickKind.None or PartyPickKind.Previous or PartyPickKind.Next or PartyPickKind.MoveTo)
        {
            // The loop goes on (viewchar.pas:1201-1209): the roster is drawn again and the menu opens again.
            Open(canvas, partyCount, current);
        }
        return new PartyPickAnswer(kind, partyIndex ?? -1);
    }
}
