using ModernGoldBox.Presentation;
using ModernGoldBox.Presentation.Menus;

namespace ChampionsOfKrynn.Presentation.MainMenu;

/// <summary>What a <see cref="WordsPrompt"/> answered.</summary>
/// <param name="Chosen">The ordinal of the word chosen, or -1.</param>
/// <param name="Cancelled">Escape.</param>
public readonly record struct WordsAnswer(int Chosen, bool Cancelled)
{
    public bool Ended => Chosen >= 0 || Cancelled;
}

/// <summary>
/// A one-line choice menu on the shared <see cref="HorizontalMenuView"/>: a query and some words on the bottom line (menucore.pas
/// MenuHorizontal). Used for the party save slots ("Save Which Game: A B C ...") and the Knight promotion words.
/// </summary>
// DECIDED (user, 2026-12-24): the keys and clicks are the shared menu's (menucore.md MC-1 to MC-8). The old port took the keyboard
// only. An extended key other than Left, Right and Escape changes nothing here, as in DKK.
public sealed class WordsPrompt
{
    private readonly HorizontalMenuView view;
    private readonly MenuClickContext context = new() { Interface = InterfaceState.MainMenu };
    private string query = string.Empty;
    private string words = string.Empty;
    private int count;

    public WordsPrompt(CanvasText text)
    {
        ArgumentNullException.ThrowIfNull(text);
        view = new HorizontalMenuView(text, new HorizontalMenu()) { LabelColor = 13, ItemColor = 10, HighlightColor = 15 };
    }

    public bool IsOpen => view.IsOpen;

    /// <summary>The query and words the menu is open with, to tell when the session asks something else.</summary>
    public string Signature => query + "\u0001" + words;

    public void Open(IndexedCanvas canvas, string question, IReadOnlyList<string> labels, int current)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        query = question;
        words = string.Join(' ', labels);
        count = labels.Count;
        Reopen(canvas, current);
    }

    public WordsAnswer PressKey(IndexedCanvas canvas, char key, bool extended)
    {
        var answer = view.PressKey(canvas, key, extended);
        return answer is { } value ? Answer(canvas, value, view.Menu.ExtendedKey) : new WordsAnswer(-1, false);
    }

    public WordsAnswer PressClick(IndexedCanvas canvas, int column, int row)
    {
        return view.PressClick(canvas, column, row, context) is { } click
            ? Answer(canvas, click.Value, click.Extended)
            : new WordsAnswer(-1, false);
    }

    private WordsAnswer Answer(IndexedCanvas canvas, byte value, bool extended)
    {
        if (!extended)
        {
            return new WordsAnswer(value, false);
        }
        if (value == 27)
        {
            return new WordsAnswer(-1, true);
        }
        Reopen(canvas, view.Menu.SelectedChoice - 1);
        return new WordsAnswer(-1, false);
    }

    private void Reopen(IndexedCanvas canvas, int current)
    {
        view.Menu.SelectedChoice = Math.Clamp(current, 0, Math.Max(0, count - 1)) + 1;
        view.Menu.EnableChoices((byte)(count - 1));
        view.Open(canvas, query, words, allowExitKeys: true);
    }
}
