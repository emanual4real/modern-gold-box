namespace ChampionsOfKrynn.Presentation.Exploration;

/// <summary>
/// The bottom-row menu of the ECL HORIZONTAL MENU opcode
/// (eclvm.pas:EclHMenu, lines 649-687), as prepared by
/// eclmenu.pas:MenuToOptions (lines 922-936), split and drawn by
/// menucore.pas:MenuHorizontal (ParseMenu and DisplayOption, lines
/// 159-197), and answered by eclmenu.pas:MenuHorizontalCharacterSelect
/// (lines 938-966).
/// </summary>
public sealed class EclHorizontalMenu
{
    /// <summary>EclHMenu builds the '~' menu in a String[50] (line 656).</summary>
    public const int MaximumBuiltLength = 50;

    /// <summary>MenuHorizontal takes the prepared menu as a TStr40.</summary>
    public const int MaximumShownLength = 40;

    /// <summary>The answer for a hotkey that names no option (line 965).</summary>
    public const byte NoOption = 255;

    private const byte LightGreen = 10;
    private const byte White = 15;

    private readonly (int First, int Last)[] options;

    private EclHorizontalMenu(
        string text,
        string hotkeys,
        (int First, int Last)[] options,
        byte menuColor,
        byte highlightColor,
        bool acceptsEnter,
        string query)
    {
        Query = query;
        Text = text;
        Hotkeys = hotkeys;
        this.options = options;
        MenuColor = menuColor;
        HighlightColor = highlightColor;
        AcceptsEnter = acceptsEnter;
    }

    /// <summary>
    /// The query MenuHorizontal prints at column 0 in LightMagenta before
    /// the menu, which starts at the query's length (menucore.pas, lines
    /// 207 and 218-219). Empty for HORIZONTAL MENU (eclvm.pas:EclHMenu,
    /// line 663); one space for PARLAY (line 1429).
    /// </summary>
    public string Query { get; }

    /// <summary>
    /// The menu as shown: lowercased, each option's first character
    /// upper-cased as its hotkey ("INN" shows as "Inn").
    /// </summary>
    public string Text { get; }

    /// <summary>The hotkeys in order (MenuToOptions's options).</summary>
    public string Hotkeys { get; }

    /// <summary>
    /// The options MenuHorizontal highlights, as zero-based inclusive
    /// column ranges of <see cref="Text"/>.
    /// </summary>
    public IReadOnlyList<(int First, int Last)> Options => options;

    /// <summary>Light green with several options, white with one (lines 669-678).</summary>
    public byte MenuColor { get; }

    /// <summary>The hotkeys' color, and the highlight's background: white.</summary>
    public byte HighlightColor { get; }

    /// <summary>A single option also accepts Enter (line 670).</summary>
    public bool AcceptsEnter { get; }

    public static EclHorizontalMenu Create(
        IReadOnlyList<string> strings,
        string query = "")
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(strings);
        if (strings.Count == 0)
        {
            throw new ArgumentException(
                "An ECL horizontal menu needs at least one option.",
                nameof(strings));
        }

        // eclvm.pas:EclHMenu, lines 680-682: '~' before each string,
        // spaces between, truncated to the String[50].
        var built = string.Join(' ', strings.Select(value => "~" + value));
        if (built.Length > MaximumBuiltLength)
        {
            built = built[..MaximumBuiltLength];
        }

        var (prepared, hotkeys) = Prepare(built);
        var text = prepared.Length > MaximumShownLength
            ? prepared[..MaximumShownLength]
            : prepared;
        var single = strings.Count == 1;
        return new(
            text,
            hotkeys,
            Parse(text),
            single ? White : LightGreen,
            White,
            single,
            query);
    }

    /// <summary>
    /// The foreground and background of one column of <see cref="Text"/>
    /// with option <paramref name="selection"/> highlighted
    /// (menucore.pas:DisplayOption, lines 188-195).
    /// </summary>
    public (byte Foreground, byte Background) ColorAt(
        int column,
        int selection)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(column);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(
            column,
            Text.Length);
        if ((uint)selection < (uint)options.Length &&
            options[selection].First <= column &&
            options[selection].Last >= column)
        {
            return (0, HighlightColor);
        }
        return IsHotkeyCharacter(Text[column])
            ? (HighlightColor, (byte)0)
            : (MenuColor, (byte)0);
    }

    /// <summary>
    /// The option a key highlights, or null when the key is not on the
    /// menu. MenuHorizontal scans the whole menu without stopping (lines
    /// 401-409), so the last match is highlighted.
    /// </summary>
    public int? FindOption(char key)
    {
        var upper = char.ToUpperInvariant(key);
        if (!IsHotkeyCharacter(upper))
        {
            return null;
        }
        int? found = null;
        for (var column = 0; column < Text.Length; column++)
        {
            if (Text[column] != upper)
            {
                continue;
            }
            for (var index = 0; index < options.Length; index++)
            {
                if (options[index].First == column)
                {
                    found = index;
                    break;
                }
            }
        }
        return found;
    }

    /// <summary>
    /// The number stored for a chosen hotkey: its place among the hotkeys,
    /// first match, else <see cref="NoOption"/> (lines 959-965).
    /// </summary>
    public byte AnswerFor(char hotkey)
    {
        var index = Hotkeys.IndexOf(char.ToUpperInvariant(hotkey));
        return index < 0 ? NoOption : checked((byte)index);
    }

    /// <summary>
    /// The number stored for Enter on option <paramref name="selection"/>:
    /// MenuHorizontal returns the option's first character (line 361).
    /// A single option returns that hotkey too, which answers 0 as Enter
    /// itself would (line 957).
    /// </summary>
    public byte AnswerForSelection(int selection)
    {
        if ((uint)selection >= (uint)options.Length ||
            options[selection].First < 0)
        {
            return AcceptsEnter ? (byte)0 : NoOption;
        }
        return AnswerFor(Text[options[selection].First]);
    }

    /// <summary>
    /// eclmenu.pas:MenuToOptions: capital letters and digits become
    /// lowercase, and each '~' is removed and the character after it
    /// upper-cased as a hotkey. SOURCE DEFECT: adding 32 to a digit makes
    /// it a capital letter ('0'..'9' become 'P'..'Y'), which MenuHorizontal
    /// then treats as the start of another option.
    /// </summary>
    private static (string Text, string Hotkeys) Prepare(string menu)
    {
        var text = new System.Text.StringBuilder(menu.Length);
        var hotkeys = new System.Text.StringBuilder();
        for (var index = 0; index < menu.Length; index++)
        {
            var value = menu[index];
            if (value == '~')
            {
                if (index + 1 >= menu.Length)
                {
                    // A trailing '~' (only after truncation): the source
                    // reads the string's stale next byte; nothing shows.
                    break;
                }
                var hotkey = char.ToUpperInvariant(menu[++index]);
                text.Append(hotkey);
                hotkeys.Append(hotkey);
                continue;
            }
            text.Append(IsHotkeyCharacter(value)
                ? (char)(value + 32)
                : value);
        }
        return (text.ToString(), hotkeys.ToString());
    }

    /// <summary>
    /// menucore.pas:ParseMenu: an option starts at each digit or capital
    /// and ends two columns before the next. With none, the one option
    /// spans the whole menu (firstChar 0 there).
    /// </summary>
    private static (int First, int Last)[] Parse(string text)
    {
        var result = new List<(int First, int Last)>();
        var first = -1;
        for (var column = 0; column < text.Length; column++)
        {
            if (!IsHotkeyCharacter(text[column]))
            {
                continue;
            }
            if (first >= 0)
            {
                result.Add((first, column - 2));
            }
            first = column;
        }
        result.Add((first, text.Length - 1));
        return result.ToArray();
    }

    private static bool IsHotkeyCharacter(char value) =>
        value is (>= '0' and <= '9') or (>= 'A' and <= 'Z');
}
