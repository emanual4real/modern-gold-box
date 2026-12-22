using DeathKnightsOfKrynn.Core.Input;
using ModernGoldBox.Presentation;

namespace DeathKnightsOfKrynn.Presentation;

/// <summary>
/// The horizontal menu on the screen's bottom lines (menucore.pas:MenuHorizontal and YesNoMenu, DKK): the label, the words with the
/// current one highlighted, and the keys. <see cref="HorizontalMenu"/> holds the rules; this draws them and feeds it the keys one at a
/// time, so the host's update loop never blocks.
/// </summary>
// Unimplemented: the menu timeout (menucore.pas:546-549), the portrait animation (menucore.pas:526-545), and the mouse and
// joystick clicks (menucore.pas:571-600), which belong to the input host and the screens that own party, map and arena.
public sealed class HorizontalMenuView(CanvasText text, HorizontalMenu menu)
{
    /// <summary>gamestart: GDVars.menuItemColor, menuLabelColor, menuHighlightColor (gameinit.pas:58-60): light green, light magenta, white.</summary>
    public byte ItemColor { get; set; } = 10;

    public byte LabelColor { get; set; } = 13;

    public byte HighlightColor { get; set; } = 15;

    /// <summary>gdconsts.pas:yesNoOptions (1185).</summary>
    public const string YesNoOptions = "Yes No";

    private string query = "";
    private int menuRow = 24;
    private bool yesNo;
    private bool allowExit;

    public HorizontalMenu Menu => menu;

    /// <summary>True from <see cref="Open"/> until a key answers the menu.</summary>
    public bool IsOpen { get; private set; }

    /// <summary>menucore.pas:MenuHorizontal, up to its key loop (134-190, 346-355): normalizes the menu and draws it.</summary>
    public void Open(IndexedCanvas canvas, string label, string words, bool allowExitKeys = false)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(label);
        ArgumentNullException.ThrowIfNull(words);
        query = label;
        allowExit = allowExitKeys;
        menu.Begin(words);
        menuRow = menu.TwoRows ? 23 : 24;
        IsOpen = true;
        if (query.Length != 0)
        {
            text.DisplayString(canvas, 0, 24, LabelColor, 0, query);
        }
        DisplayOption(canvas);
    }

    /// <summary>menucore.pas:YesNoMenu (995-1005): the menu "Yes No" with the default one selected; Escape or an extended key asks again.</summary>
    public void OpenYesNo(IndexedCanvas canvas, string label, int defaultChoice)
    {
        menu.SelectedChoice = defaultChoice + 1;
        menu.EnableChoices(1);
        yesNo = true;
        Open(canvas, label, YesNoOptions);
    }

    /// <summary>
    /// One key to the menu: draws the new selection, and returns the answer when the key ends it (the ordinal of the word, or the
    /// extended key's code with <see cref="HorizontalMenu.ExtendedKey"/> set), otherwise null. A yes/no menu that gets any other
    /// answer opens again, as the source's loop does.
    /// </summary>
    public byte? PressKey(IndexedCanvas canvas, char key, bool extended)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        if (!IsOpen)
        {
            return null;
        }
        var answer = menu.PressKey(key, extended, allowExit);
        if (answer is null)
        {
            DisplayOption(canvas);
            return null;
        }
        if (yesNo && answer.Value >= 2)
        {
            OpenYesNo(canvas, query, menu.SelectedChoice - 1);
            return null;
        }
        DisplayOption(canvas);
        IsOpen = false;
        yesNo = false;
        return answer;
    }

    /// <summary>menucore.pas:DisplayOption (186-215): the words, the current one in reverse; a hotkey in the highlight color.</summary>
    private void DisplayOption(IndexedCanvas canvas)
    {
        var words = menu.WorkMenu;
        var current = menu.SelectedChoice;
        var currentFirst = menu.FirstCharacter(current);
        var currentLast = menu.LastCharacter(current);
        var column = 1;
        var row = menuRow;
        for (var index = 1; index <= words.Length; index++)
        {
            var character = words[index - 1];
            if (character == '@')
            {
                CanvasText.ClearRect(canvas, query.Length + column - 1, row, 39, row);
                row++;
                column = 1;
                continue;
            }
            var inCurrent = currentFirst <= index && currentLast >= index && HighlightColor != 0;
            var hotkey = character is >= '0' and <= '9' or >= 'A' and <= 'Z';
            if (inCurrent)
            {
                text.RenderChar(canvas, query.Length + column - 1, row, 0, HighlightColor, 1, character, true);
            }
            else if (hotkey)
            {
                text.RenderChar(canvas, query.Length + column - 1, row, HighlightColor, 0, 1, character, true);
            }
            else
            {
                text.RenderChar(canvas, query.Length + column - 1, row, ItemColor, 0, 1, character, true);
            }
            column++;
        }
        if (query.Length + column - 1 <= 39)
        {
            CanvasText.ClearRect(canvas, query.Length + column - 1, row, 39, row);
        }
    }
}
