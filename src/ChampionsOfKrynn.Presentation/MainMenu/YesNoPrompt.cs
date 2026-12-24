using ModernGoldBox.Presentation;
using ModernGoldBox.Presentation.Menus;

namespace ChampionsOfKrynn.Presentation.MainMenu;

/// <summary>
/// menucore.pas:YesNoMenu (CoK; DKK 995-1005) on the shared <see cref="HorizontalMenuView"/>: a question and the words Yes and No on
/// the bottom line. Keys and clicks are the shared menu's; Escape or an extended key asks again, as the source's loop does.
/// </summary>
// DECIDED (user, 2026-12-24): the keys and clicks are the shared menu's (menucore.md MC-1 to MC-8). The old port took the keyboard
// only, so a click on Yes or No did nothing.
public sealed class YesNoPrompt
{
    private readonly HorizontalMenuView view;
    private readonly MenuClickContext context = new() { Interface = InterfaceState.MainMenu };
    private string query = string.Empty;

    public YesNoPrompt(CanvasText text)
    {
        ArgumentNullException.ThrowIfNull(text);
        view = new HorizontalMenuView(text, new HorizontalMenu()) { LabelColor = 13, ItemColor = 10, HighlightColor = 15 };
    }

    public bool IsOpen => view.IsOpen;

    /// <summary>The question the menu is open with.</summary>
    public string Query => query;

    /// <summary>Opens the menu on <paramref name="defaultChoice"/> (0 Yes, 1 No).</summary>
    public void Open(IndexedCanvas canvas, string question, int defaultChoice)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        query = question;
        view.OpenYesNo(canvas, question, defaultChoice);
    }

    /// <summary>True for Yes, false for No, null when the menu goes on.</summary>
    public bool? PressKey(IndexedCanvas canvas, char key, bool extended) =>
        Choice(view.PressKey(canvas, key, extended));

    public bool? PressClick(IndexedCanvas canvas, int column, int row)
    {
        var click = view.PressClick(canvas, column, row, context);
        if (click is not { } value)
        {
            return null;
        }
        return value.Extended ? Reopen(canvas) : Choice(value.Value);
    }

    private bool? Choice(byte? answer) => answer is { } value ? (value == 0) : null;

    private bool? Reopen(IndexedCanvas canvas)
    {
        view.OpenYesNo(canvas, query, 1);
        return null;
    }
}
