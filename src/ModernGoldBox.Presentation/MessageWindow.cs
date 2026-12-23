namespace ModernGoldBox.Presentation;

/// <summary>
/// The message window's text flow: textrend.pas:DisplayMessageWindow (308-387, DKK). Words are put on the text cursor and wrap
/// at the window's right edge; when the text runs past the bottom, the window waits for a key (the "press any key" prompt), is
/// cleared, and the text goes on from its top. The source blocks on the key; here <see cref="Print"/> returns while
/// <see cref="IsWaiting"/> and <see cref="Continue"/> is the key.
/// </summary>
// The slow text delay (textrend.pas:318-319, GDVars.slowText, textDelay * 3) is CharacterDelayMilliseconds: with it above zero a page is
// revealed a character at a time by Advance, and IsRevealing is true meanwhile. The default of zero draws a page at once.
public sealed class MessageWindow(CanvasText text)
{
    /// <summary>gdconsts.pas:pressAnyKey (953).</summary>
    public const string PressAnyKey = "press any key to continue";

    /// <summary>gdconsts.pas:messageRow and messageColumn (1475, 1477): where the prompt goes.</summary>
    public const int MessageRow = 24;

    private const byte LightMagenta = 13;

    private readonly record struct Placed(int Column, int Row, char Character);

    private readonly record struct Page(bool ClearBefore, List<Placed> Cells);

    private readonly Queue<Page> pending = new();
    private (int UpperLeftColumn, int UpperLeftRow, int LowerRightColumn, int LowerRightRow, byte Foreground, byte Background) window;

    /// <summary>GDVars.currentColumn: the text cursor.</summary>
    public int Column { get; set; }

    /// <summary>GDVars.currentRow.</summary>
    public int Row { get; set; }

    /// <summary>The pause after each character (textrend.pas:323, textDelay * 3 milliseconds); zero shows a page at once.</summary>
    public double CharacterDelayMilliseconds { get; set; }

    /// <summary>True while a page is being written a character at a time.</summary>
    public bool IsRevealing => revealing is not null;

    private List<Placed>? revealing;
    private int revealed;
    private double revealClock;

    /// <summary>Time passes: the characters of the page whose delay has run out are drawn.</summary>
    public void Advance(IndexedCanvas canvas, double elapsedMilliseconds)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        if (revealing is null)
        {
            return;
        }
        revealClock += elapsedMilliseconds;
        while (revealed < revealing.Count && revealClock >= CharacterDelayMilliseconds)
        {
            Draw(canvas, revealing[revealed++]);
            revealClock -= CharacterDelayMilliseconds;
        }
        if (revealed >= revealing.Count)
        {
            revealing = null;
            Prompt(canvas);
        }
    }

    /// <summary>True while a page is waiting for a key.</summary>
    public bool IsWaiting => pending.Count > 0;

    /// <summary>
    /// Writes the text in the window, from the cursor (or the window's corner when the cursor is outside it, or
    /// <paramref name="clearFirst"/>). Stops at the first "press any key" and waits.
    /// </summary>
    public void Print(
        IndexedCanvas canvas,
        int upperLeftColumn,
        int upperLeftRow,
        int lowerRightColumn,
        int lowerRightRow,
        byte foreground,
        byte background,
        bool clearFirst,
        string source)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(source);
        if (upperLeftColumn > 39 || upperLeftRow > 24 || lowerRightColumn > 39 || lowerRightRow > 39)
        {
            return;
        }
        while (revealing is not null)
        {
            // A new text while one is still being written: the rest of it is drawn at once.
            Advance(canvas, double.MaxValue / 4);
        }
        pending.Clear();
        window = (upperLeftColumn, upperLeftRow, lowerRightColumn, lowerRightRow, foreground, background);
        if (Column < upperLeftColumn || Column > lowerRightColumn || Row < upperLeftRow || Row > lowerRightRow)
        {
            Column = upperLeftColumn;
            Row = upperLeftRow;
        }
        if (clearFirst)
        {
            CanvasText.ClearRect(canvas, upperLeftColumn, upperLeftRow, lowerRightColumn, lowerRightRow);
            Column = upperLeftColumn;
            Row = upperLeftRow;
        }
        Flow(source);
        Show(canvas);
    }

    /// <summary>A key at the prompt: clears the window and shows the next page.</summary>
    public void Continue(IndexedCanvas canvas)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        if (IsWaiting)
        {
            Show(canvas);
        }
    }

    // Draws pages from the queue up to the next break; a page that follows a break clears the window first.
    private void Show(IndexedCanvas canvas)
    {
        var (ulc, ulr, lrc, lrr, _, _) = window;
        if (pending.Count == 0)
        {
            return;
        }
        var page = pending.Dequeue();
        if (page.ClearBefore)
        {
            CanvasText.ClearRect(canvas, ulc, ulr, lrc, lrr);
        }
        if (CharacterDelayMilliseconds > 0 && page.Cells.Count > 0)
        {
            revealing = page.Cells;
            revealed = 0;
            revealClock = 0;
            return;
        }
        foreach (var cell in page.Cells)
        {
            Draw(canvas, cell);
        }
        Prompt(canvas);
    }

    private void Draw(IndexedCanvas canvas, Placed cell) =>
        text.RenderChar(canvas, cell.Column, cell.Row, window.Foreground, window.Background, 1, cell.Character, true);

    private void Prompt(IndexedCanvas canvas)
    {
        if (pending.Count > 0)
        {
            // DisplayAndPause(LightMagenta, Black, pressAnyKey) (textrend.pas:439-447).
            text.PrintSpaces(canvas, 0, MessageRow, 0, CanvasText.Columns);
            text.DisplayString(canvas, 0, MessageRow, LightMagenta, 0, PressAnyKey);
        }
    }

    private static bool IsBreak(char c) => c is '!' or ',' or '-' or '.' or ':' or ';' or '?';

    // The loop of DisplayMessageWindow, 1-based as in the source, recording what it would draw.
    private void Flow(string source)
    {
        var (ulc, ulr, lrc, lrr, _, _) = window;
        var length = source.Length;
        if (length == 0)
        {
            return;
        }
        var page = new Page(false, []);
        var index = 1;
        var column = Column;
        var row = Row;
        char At(int position) => source[position - 1];

        void PrintWord(int lineEnd)
        {
            while (index <= lineEnd)
            {
                page.Cells.Add(new Placed(column, row, At(index)));
                index++;
                column++;
            }
        }

        do
        {
            var lineEnd = index;
            while (lineEnd < length && IsBreak(At(lineEnd)))
            {
                lineEnd++;
            }
            while (lineEnd < length && !IsBreak(At(lineEnd)) && At(lineEnd) != ' ')
            {
                lineEnd++;
            }
            if (At(lineEnd) != ' ')
            {
                while (lineEnd + 1 < length && IsBreak(At(lineEnd + 1)))
                {
                    lineEnd++;
                }
            }
            if (lineEnd - index + column > lrc)
            {
                if (lineEnd - index + column == lrc && At(lineEnd) == ' ')
                {
                    lineEnd--;
                    PrintWord(lineEnd);
                }
                column = ulc;
                row++;
                while (index < length && At(index) == ' ')
                {
                    index++;
                }
                if (row > lrr && index < length)
                {
                    column = ulc;
                    row = ulr;
                    pending.Enqueue(page);
                    page = new Page(true, []);
                    PrintWord(lineEnd);
                }
            }
            else
            {
                PrintWord(lineEnd);
            }
        }
        while (index <= length);
        if (column > lrc)
        {
            column = ulc;
            row++;
        }
        Column = column;
        Row = row;
        pending.Enqueue(page);
    }
}
