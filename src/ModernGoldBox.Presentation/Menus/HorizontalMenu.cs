namespace ModernGoldBox.Presentation.Menus;

/// <summary>
/// menucore.pas (DKK) MenuHorizontal: the keyboard rules of the one- or two-line menu on the bottom lines. A menu is a string whose
/// words each start with a capital or digit (the hotkey); '@' starts the second line. Drawing, the timeout, the portrait animation and the
/// mouse and joystick are the screen's.
/// </summary>
// This class is the keyboard model only. HorizontalMenuView does the drawing, the mouse clicks and the timeout.
// Unimplemented: the portrait animation (menucore.pas:526-545; CoK menucore.pas:221-237; PoR OVL25.PAS:115, ReadPromptChoice, on its PIC pictures) and the joystick (CoK menucore.pas:426-429).
public sealed class HorizontalMenu
{
    private const int ChoiceSlots = 20;
    private static readonly byte[] DigitKeys = [79, 80, 81, 75, 32, 77, 71, 72, 73];

    /// <summary>GDVars.enabledChoices[i].ordinal: the ordinal of the word offered in each slot, 255 for none.</summary>
    public byte[] Ordinals { get; } = Enumerable.Repeat((byte)255, ChoiceSlots).ToArray();

    /// <summary>GDVars.enabledChoices[i].key: the hotkey of the word in each slot.</summary>
    public char[] Keys { get; } = Enumerable.Repeat((char)255, ChoiceSlots).ToArray();

    private readonly int[] first = new int[21];
    private readonly int[] last = new int[21];
    private int firstRowSpans;

    /// <summary>GDVars.selectedChoice, from 1.</summary>
    public int SelectedChoice { get; set; }

    /// <summary>GDVars.menuExtendedKey: set when the answer is an extended or escape key.</summary>
    public bool ExtendedKey { get; private set; }

    /// <summary>The menu as offered (workMenu): the enabled words only.</summary>
    public string WorkMenu { get; private set; } = "";

    public bool TwoRows { get; private set; }

    /// <summary>spans[0].last: the number of words.</summary>
    public int WordCount => last[0];

    public int FirstCharacter(int span) => first[span];

    /// <summary>spans[span].last: the last character of a word, from 1.</summary>
    public int LastCharacter(int span) => last[span];

    /// <summary>menucore.pas:EnableChoices: offers ordinals 0..maximum.</summary>
    public void EnableChoices(byte maximum)
    {
        Array.Fill(Ordinals, (byte)255);
        Array.Fill(Keys, (char)255);
        for (var i = 0; i <= maximum && i < ChoiceSlots; i++)
        {
            Ordinals[i] = (byte)i;
        }
    }

    /// <summary>menucore.pas:AppendChoice: offers one more ordinal.</summary>
    public void AppendChoice(byte ordinal, ref byte count)
    {
        if (count < ChoiceSlots)
        {
            Ordinals[count] = ordinal;
        }
        count++;
    }

    /// <summary>menucore.pas:MenuHorizontal's setup: NormalizeMenu, the row choice and BuildSpans.</summary>
    // SOURCE DEFECT (C# requirement): menucore.pas:446-475 NormalizeMenu reads workMenu[len] on an empty menu and menu[index] one past
    // the end; the empty menu stays empty and the end reads as no capital here. Slots past 19 are not recorded.
    public void Begin(string menu)
    {
        var work = new System.Text.StringBuilder();
        var slot = 0;
        var ordinal = 0;
        var index = 0;
        while (index < menu.Length)
        {
            if (IsHotkey(menu[index]))
            {
                if (slot < ChoiceSlots && Ordinals[slot] == ordinal)
                {
                    Keys[slot] = menu[index];
                    var start = index;
                    index++;
                    while (index < menu.Length && !IsHotkey(menu[index]))
                    {
                        index++;
                    }
                    work.Append(menu, start, index - start);
                    slot++;
                }
                else
                {
                    index++;
                }
                ordinal++;
            }
            else
            {
                index++;
            }
        }
        if (work.Length > 0 && work[^1] == ' ')
        {
            work.Length--;
        }
        WorkMenu = work.ToString();
        TwoRows = WorkMenu.Contains('@');
        ExtendedKey = false;
        BuildSpans();
        if (SelectedChoice > last[0] || SelectedChoice == 0)
        {
            SelectedChoice = 1;
        }
    }

    /// <summary>menucore.pas:BuildSpans: each word's first and last character (from 1), and where the second row starts.</summary>
    private void BuildSpans()
    {
        Array.Clear(first, 1, 20);
        Array.Clear(last, 1, 20);
        var span = 1;
        for (var i = 1; i <= WorkMenu.Length; i++)
        {
            var c = WorkMenu[i - 1];
            if (IsHotkey(c))
            {
                if (first[span] == 0)
                {
                    first[span] = i;
                }
                else
                {
                    last[span] = i - 2;
                    span++;
                    first[span] = i;
                }
            }
            else if (c == '@')
            {
                firstRowSpans = span;
            }
        }
        last[span] = WorkMenu.Length;
        last[0] = span;
    }

    private static bool IsHotkey(char c) => c is >= '0' and <= '9' or >= 'A' and <= 'Z';

    /// <summary>menucore.pas:MapMenuKey: the ordinal of the word a key picks, 255 for none, or the key itself for an extended key.</summary>
    public byte MapMenuKey(char key)
    {
        if (ExtendedKey)
        {
            return (byte)key;
        }
        for (var i = 0; i < ChoiceSlots; i++)
        {
            if (Keys[i] == key)
            {
                return Ordinals[i];
            }
        }
        return 255;
    }

    /// <summary>GDVars.menuClickChanged: the last click chose a word that was not the highlighted one.</summary>
    public bool ClickChanged { get; private set; }

    /// <summary>
    /// menucore.pas:HandleMenuRowClick (327-355): a click on the menu's rows picks the word under the column. <paramref name="menuRow"/>
    /// is the row of the first line (23 or 24) and <paramref name="queryLength"/> the label's width. Returns the answer, or null when
    /// no word was hit.
    /// </summary>
    public byte? ClickWord(int column, int row, int menuRow, int queryLength)
    {
        column++;
        if (queryLength >= column)
        {
            return null;
        }
        column -= queryLength;
        var at = WorkMenu.IndexOf('@') + 1;
        if (TwoRows)
        {
            if (menuRow < row)
            {
                column += at;
            }
            else if (at <= column)
            {
                return null;
            }
        }
        for (var current = 1; current <= last[0]; current++)
        {
            if (first[current] <= column && last[current] >= column)
            {
                ClickChanged = current != SelectedChoice;
                SelectedChoice = current;
                ExtendedKey = false;
                return MapMenuKey(WorkMenu[first[current] - 1]);
            }
        }
        return null;
    }

    /// <summary>menucore.pas:AcceptCurrent (217-224): the answer for Enter, the highlighted word's hotkey.</summary>
    public byte AcceptCurrent()
    {
        ExtendedKey = false;
        var c = first[SelectedChoice] > 0 ? WorkMenu[first[SelectedChoice] - 1] : (char)13;
        return MapMenuKey(c == 0 ? (char)13 : c);
    }

    /// <summary>GDVars.menuExtendedKey, set by a click that answers with an arrow or Escape.</summary>
    public void SetExtendedKey(bool extended) => ExtendedKey = extended;

    private void MoveLeft() => SelectedChoice = SelectedChoice == 1 ? last[0] : SelectedChoice - 1;

    private void MoveRight() => SelectedChoice = SelectedChoice == last[0] ? 1 : SelectedChoice + 1;

    private void MoveVertical()
    {
        if (SelectedChoice <= firstRowSpans)
        {
            SelectedChoice += firstRowSpans;
            if (SelectedChoice > last[0])
            {
                SelectedChoice = last[0];
            }
        }
        else
        {
            SelectedChoice -= firstRowSpans;
            if (SelectedChoice > firstRowSpans)
            {
                SelectedChoice = firstRowSpans;
            }
        }
    }

    /// <summary>
    /// The keyboard branch of MenuHorizontal's loop, one key at a time. <paramref name="extended"/> is the key after a #0 prefix (an arrow
    /// or function key). Returns the answer (MapMenuKey) when the menu is done, otherwise null.
    /// </summary>
    public byte? PressKey(char key, bool extended, bool allowExit)
    {
        var done = false;
        byte forced = 0;
        if (extended)
        {
            ExtendedKey = true;
            done = true;
            if (last[0] > 1)
            {
                switch (key)
                {
                    case (char)75: MoveLeft(); done = false; break;
                    case (char)77: MoveRight(); done = false; break;
                    case (char)72 or (char)80:
                        if (TwoRows)
                        {
                            MoveVertical();
                            done = false;
                        }
                        break;
                }
            }
        }
        else
        {
            ExtendedKey = false;
            if (key == (char)27)
            {
                ExtendedKey = true;
                done = true;
            }
            else if (key == (char)13)
            {
                // AcceptCurrent
                ExtendedKey = false;
                var c = first[SelectedChoice] > 0 ? WorkMenu[first[SelectedChoice] - 1] : (char)13;
                key = c == 0 ? (char)13 : c;
                done = true;
            }
            else
            {
                key = char.ToUpperInvariant(key);
                forced = MapMenuKey(key);
                if (forced != 255)
                {
                    for (var scan = 1; scan <= WorkMenu.Length; scan++)
                    {
                        if (WorkMenu[scan - 1] == key)
                        {
                            done = true;
                            var span = 1;
                            while (span < 20 && scan != first[span])
                            {
                                span++;
                            }
                            SelectedChoice = span;
                        }
                    }
                }
                if (!done && last[0] > 1)
                {
                    if (key == '4')
                    {
                        MoveLeft();
                    }
                    else if (key == '6')
                    {
                        MoveRight();
                    }
                    else if (key is ('2' or '8' or (char)72 or (char)80) && TwoRows)
                    {
                        MoveVertical();
                    }
                }
                if (allowExit && (key is >= '1' and <= '9' || key == '\\'))
                {
                    // SOURCE DEFECT: menucore.pas, line 418 [CoK] turns '\' into the character '7' (55) and returns it as an extended
                    // key, where the digit '7' is reinterpreted as Home (71). No caller tests scan code 55, so '\' acts as an
                    // unknown extended key.
                    var mapped = key == '\\' ? '7' : (char)DigitKeys[key - '1'];
                    key = mapped;
                    forced = (byte)key;
                    ExtendedKey = true;
                    done = true;
                    return forced;
                }
            }
        }
        return done ? MapMenuKey(key) : null;
    }
}
