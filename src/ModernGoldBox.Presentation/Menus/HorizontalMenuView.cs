using ModernGoldBox.Presentation;

namespace ModernGoldBox.Presentation.Menus;

/// <summary>What a click answered: the value as <see cref="HorizontalMenu"/> gives it, and what the click chose beyond a key.</summary>
/// <param name="Modify">The click was on the Modify Character sheet; <paramref name="ModifyRow"/> is the field, if it was on one.</param>
public sealed record ClickAnswer(byte Value, bool Extended, int? PartyIndex, int? ModifyRow, bool Modify = false);

/// <summary>
/// The horizontal menu on the screen's bottom lines (menucore.pas:MenuHorizontal and YesNoMenu, DKK): the label, the words with the
/// current one highlighted, and the keys. <see cref="HorizontalMenu"/> holds the rules; this draws them and feeds it the keys one at a
/// time, so the host's update loop never blocks.
/// </summary>
// The picture animation of the key loop (menucore.pas:526-545) is PictureAnimation, which the host runs; the waiting for the
// mouse button's release (menucore.pas:632-640) is the host's edge-triggered click.
public sealed class HorizontalMenuView(CanvasText text, HorizontalMenu menu)
{
    /// <summary>gamestart: GDVars.menuItemColor, menuLabelColor, menuHighlightColor (gameinit.pas:58-60): light green, light magenta, white.</summary>
    public byte ItemColor { get; set; } = 10;

    public byte LabelColor { get; set; } = 13;

    public byte HighlightColor { get; set; } = 15;

    /// <summary>gdconsts.pas:yesNoOptions (1185).</summary>
    public const string YesNoOptions = "Yes No";

    private double timeoutMilliseconds;
    private byte timeoutAnswer;
    private double waitedMilliseconds;
    private string query = "";
    private int menuRow = 24;
    private bool yesNo;
    private bool allowExit;

    /// <summary>True when the last click was taken by a vertical menu's list (HandleHotspotClick).</summary>
    public bool LastClickWasHotspot { get; private set; }

    public HorizontalMenu Menu => menu;

    /// <summary>How many times a key or a click has answered the menu.</summary>
    public int Answers { get; private set; }

    /// <summary>True from <see cref="Open"/> until a key answers the menu.</summary>
    public bool IsOpen { get; private set; }

    /// <summary>
    /// GDVars.menuTimeout and menuTimeoutKey (menucore.pas:545-549): after <paramref name="milliseconds"/> with no answer the menu
    /// answers <paramref name="answer"/>, as if that word had been chosen. Set before <see cref="Open"/>; it lasts for one answer.
    /// </summary>
    public void SetTimeout(double milliseconds, byte answer)
    {
        timeoutMilliseconds = milliseconds;
        timeoutAnswer = answer;
        waitedMilliseconds = 0;
    }

    /// <summary>Time passes on an open menu; returns the timeout's answer once it has run out, otherwise null.</summary>
    public byte? Advance(double elapsedMilliseconds)
    {
        if (!IsOpen || timeoutMilliseconds <= 0)
        {
            return null;
        }
        waitedMilliseconds += elapsedMilliseconds;
        if (waitedMilliseconds < timeoutMilliseconds)
        {
            return null;
        }
        menu.SetExtendedKey(false);
        IsOpen = false;
        yesNo = false;
        timeoutMilliseconds = 0;
        return timeoutAnswer;
    }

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
        Answers++;
        IsOpen = false;
        yesNo = false;
        timeoutMilliseconds = 0;
        return answer;
    }

    /// <summary>gdconsts.pas:aimPrompt (1161).</summary>
    public const string AimPrompt = "aim: ";

    /// <summary>
    /// A click, which arrives as Enter with the mouse flag (menucore.pas:571-621): the first rule that matches turns it into an answer.
    /// <paramref name="column"/> and <paramref name="row"/> are the pointer's character cell. Returns null when the click does nothing.
    /// </summary>
    public ClickAnswer? PressClick(IndexedCanvas canvas, int column, int row, MenuClickContext context)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(context);
        if (!IsOpen)
        {
            return null;
        }
        ClickAnswer? answer;
        LastClickWasHotspot = false;
        if (MenuClickRules.PartyClick(context, column, row))
        {
            // HandlePartyClick (232-263).
            var index = row - context.PartyPanel.Top;
            if (index < 0 || index >= context.PartyCount)
            {
                return null;
            }
            var chosen = context.SelectionMode ? context.SelectionIndex : context.CurrentIndex;
            if (index != chosen)
            {
                answer = Finish(72, true, partyIndex: index);
            }
            else
            {
                answer = Finish(menu.AcceptCurrent(), false);
            }
        }
        else if (MenuClickRules.ArenaClick(context, column, row))
        {
            answer = Finish(MenuClickRules.ArenaKey(context.ArenaOrigin.X, context.ArenaOrigin.Y, column, row), true);
        }
        else if (MenuClickRules.ViewAreaClick(context, column, row))
        {
            answer = Finish(MenuClickRules.ViewAreaKey(column, row), true);
        }
        else if (MenuClickRules.WildernessClick(context, column, row))
        {
            answer = Finish(MenuClickRules.WildernessKey(context.Wild.X, context.Wild.Y, column, row), true);
        }
        else if (menuRow <= row)
        {
            if (menu.ClickWord(column, row, menuRow, query.Length) is not { } word)
            {
                return null;
            }
            answer = Finish(word, false);
        }
        else if (context.ModifyActive)
        {
            var (handled, modifyRow) = MenuClickRules.ModifyClick(column, row);
            if (!handled)
            {
                return null;
            }
            answer = Finish(72, true, modifyRow: modifyRow, modify: true);
        }
        else if (MenuClickRules.VerticalMenuClicked(context, column))
        {
            // HandleHotspotClick: a click on or below a list line accepts the current line.
            if (!MenuClickRules.HotspotClick(context, row))
            {
                return null;
            }
            LastClickWasHotspot = true;
            answer = Finish(menu.AcceptCurrent(), false);
        }
        else if (context.Interface == InterfaceState.InCombat && row <= 22)
        {
            if (menu.TwoRows)
            {
                answer = Finish(menu.MapMenuKey((char)84), false);
            }
            else if (query == AimPrompt)
            {
                answer = Finish(menu.MapMenuKey((char)77), false);
            }
            else
            {
                return null;
            }
        }
        else if (menu.WordCount > 1)
        {
            // DECIDED (user, 2026-12-24): a click on blank screen does nothing, in every menu of both games. CoK menucore.pas:608-610 and
            // DKK 595-597 turn any other click on a menu of several words into Escape, so a stray click left the menu.
            return null;
        }
        else
        {
            answer = Finish(menu.MapMenuKey((char)13), false);
        }
        return answer;
    }

    private ClickAnswer Finish(byte value, bool extended, int? partyIndex = null, int? modifyRow = null, bool modify = false)
    {
        menu.SetExtendedKey(extended);
        Answers++;
        IsOpen = false;
        yesNo = false;
        timeoutMilliseconds = 0;
        return new ClickAnswer(value, extended, partyIndex, modifyRow, modify);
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
