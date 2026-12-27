namespace ModernGoldBox.Presentation;

/// <summary>
/// textrend.pas:ReadString (389-422, DKK): the line on the message row where the player types. The source blocks on ReadKey; here
/// <see cref="PressKey"/> takes the keys one at a time and returns the reply when Enter or Escape ends it.
/// </summary>
// SOURCE DEFECT: textrend.pas:395-420 ends on Escape as on Enter and returns what was typed so far, so Escape does not cancel; kept.
// SOURCE DEFECT: textrend.pas:402-406 puts the first typed character one cell after the query (col is Length(query), then Inc), leaving a gap
// when the query does not end in a space; kept.
public sealed class StringPrompt(CanvasText text)
{
    private readonly System.Text.StringBuilder reply = new();
    private byte maxLength;
    private int column;

    public bool IsOpen { get; private set; }

    /// <summary>What has been typed.</summary>
    public string Text => reply.ToString();

    /// <summary>The start of ReadString: the message row cleared and the query shown.</summary>
    public void Begin(IndexedCanvas canvas, string prompt, byte foreground, byte background, byte maximum)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(prompt);
        text.PrintSpaces(canvas, 0, MessageWindow.MessageRow, 0, CanvasText.Columns);
        text.DisplayString(canvas, 0, MessageWindow.MessageRow, foreground, background, prompt);
        maxLength = maximum;
        column = prompt.Length;
        reply.Clear();
        IsOpen = true;
    }

    /// <summary>One key (<paramref name="extended"/> for an arrow or function key, which is ignored). Returns the reply in upper case when Enter or Escape ends the line.</summary>
    public string? PressKey(IndexedCanvas canvas, char key, bool extended)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        if (!IsOpen)
        {
            return null;
        }
        if (extended)
        {
            return null;
        }
        if (key is >= ' ' and <= 'z')
        {
            if (reply.Length < maxLength)
            {
                reply.Append(key);
                column++;
                text.DisplayString(canvas, column, MessageWindow.MessageRow, 15, 0, key.ToString());
            }
            return null;
        }
        if (key == '\b')
        {
            if (reply.Length > 0)
            {
                reply.Length--;
                text.PrintSpaces(canvas, column, MessageWindow.MessageRow, 0, 1);
                column--;
            }
            return null;
        }
        if (key is '\r' or '\u001b')
        {
            text.PrintSpaces(canvas, 0, MessageWindow.MessageRow, 0, CanvasText.Columns);
            IsOpen = false;
            return reply.ToString().ToUpperInvariant();
        }
        return null;
    }
}

/// <summary>textrend.pas:ReadNumber (424-437, DKK): <see cref="StringPrompt"/> again until the reply is a number from 0 to 65536.</summary>
// SOURCE DEFECT: textrend.pas:431-433 accepts 65536 and returns it as a Word, which wraps to 0; the port wraps it the same way (unchecked).
public sealed class NumberPrompt(CanvasText text)
{
    private readonly StringPrompt line = new(text);
    private string query = "";
    private byte foreground;
    private byte background;

    public bool IsOpen => line.IsOpen;

    /// <summary>What has been typed.</summary>
    public string Text => line.Text;

    public void Begin(IndexedCanvas canvas, string prompt, byte fg, byte bg)
    {
        query = prompt;
        foreground = fg;
        background = bg;
        line.Begin(canvas, prompt, fg, bg, 6);
    }

    /// <summary>One key. Returns the number when a valid one has been entered; an invalid reply asks again.</summary>
    public ushort? PressKey(IndexedCanvas canvas, char key, bool extended)
    {
        if (line.PressKey(canvas, key, extended) is not { } reply)
        {
            return null;
        }
        if (Parse(reply) is { } number)
        {
            return unchecked((ushort)number);
        }
        line.Begin(canvas, query, foreground, background, 6);
        return null;
    }

    /// <summary>
    /// Pascal's Val into a LongInt, then the check of lines 431-433: leading blanks, an optional sign, decimal digits or a $ and hex
    /// digits; nothing else, and not empty. The value must be from 0 to 65536.
    /// </summary>
    public static long? Parse(string reply)
    {
        ArgumentNullException.ThrowIfNull(reply);
        var value = reply.TrimStart(' ');
        var negative = false;
        if (value.StartsWith('-') || value.StartsWith('+'))
        {
            negative = value[0] == '-';
            value = value[1..];
        }
        var hex = value.StartsWith('$');
        if (hex)
        {
            value = value[1..];
        }
        if (value.Length == 0)
        {
            return null;
        }
        long number = 0;
        foreach (var c in value)
        {
            var digit = c is >= '0' and <= '9' ? c - '0' : hex && c is >= 'A' and <= 'F' ? c - 'A' + 10 : -1;
            if (digit < 0)
            {
                return null;
            }
            number = number * (hex ? 16 : 10) + digit;
        }
        number = negative ? -number : number;
        return number is < 0 or > 65536 ? null : number;
    }
}

/// <summary>
/// textrend.pas:DisplayAndPause (439-447) and PrintAndPause (480-486), PauseOnly (488-491): a message on the message row that waits for a
/// key, or for the text delay (<c>textDelay * 100</c> milliseconds) and clears itself. The source blocks; here <see cref="Advance"/> is the clock
/// and <see cref="PressKey"/> the key.
/// </summary>
public sealed class MessagePause(CanvasText text)
{
    /// <summary>GDVars.textDelay (gameinit.pas:166, 280): 4.</summary>
    public byte TextDelay { get; set; } = 4;

    private double remainingMilliseconds;
    private bool waitingForKey;
    private bool clearWhenDone;

    public bool IsWaiting => waitingForKey || remainingMilliseconds > 0;

    private void Show(IndexedCanvas canvas, string message, byte foreground, byte background)
    {
        text.PrintSpaces(canvas, 0, MessageWindow.MessageRow, 0, CanvasText.Columns);
        text.DisplayString(canvas, 0, MessageWindow.MessageRow, foreground, background, message);
    }

    /// <summary>DisplayAndPause: the message stays until a key.</summary>
    public void DisplayAndPause(IndexedCanvas canvas, byte foreground, byte background, string message)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        Show(canvas, message, foreground, background);
        waitingForKey = true;
    }

    /// <summary>PrintAndPause: the message stays for the text delay, then the row is cleared.</summary>
    public void PrintAndPause(IndexedCanvas canvas, string message, byte foreground, byte background)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        Show(canvas, message, foreground, background);
        clearWhenDone = true;
        remainingMilliseconds = TextDelay * 100;
        if (remainingMilliseconds == 0)
        {
            End(canvas);
        }
    }

    /// <summary>PauseOnly: waits the text delay with nothing shown or cleared.</summary>
    public void PauseOnly()
    {
        clearWhenDone = false;
        remainingMilliseconds = TextDelay * 100;
    }

    /// <summary>A key; ends a DisplayAndPause. The message stays on the row, as in the source.</summary>
    public void PressKey()
    {
        waitingForKey = false;
    }

    /// <summary>Time passes; returns true when a timed pause has just ended (and clears the row if it was a PrintAndPause).</summary>
    public bool Advance(IndexedCanvas canvas, double elapsedMilliseconds)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        if (remainingMilliseconds <= 0)
        {
            return false;
        }
        remainingMilliseconds -= elapsedMilliseconds;
        if (remainingMilliseconds > 0)
        {
            return false;
        }
        remainingMilliseconds = 0;
        End(canvas);
        return true;
    }

    private void End(IndexedCanvas canvas)
    {
        // PrintAndPause clears the row after the delay; PauseOnly alone draws nothing, so the row is left as it was.
        if (clearWhenDone)
        {
            text.PrintSpaces(canvas, 0, MessageWindow.MessageRow, 0, CanvasText.Columns);
        }
    }
}
