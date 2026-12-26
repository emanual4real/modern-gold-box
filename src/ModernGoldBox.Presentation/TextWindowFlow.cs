namespace ModernGoldBox.Presentation;

/// <summary>One stretch of text printed on one row of a message window.</summary>
public readonly record struct TextWindowRun(int Column, int Row, string Text);

/// <summary>
/// The runs shown together. <paramref name="ClearBefore"/> is set on a page that follows "press any key": the window is cleared first.
/// </summary>
public sealed record TextWindowPage(bool ClearBefore, IReadOnlyList<TextWindowRun> Runs);

/// <summary>
/// The text cursor a message window keeps between calls (GDVars.curCol and
/// GDVars.curRow), so a second call without clearing continues after the
/// first one's text.
/// </summary>
public sealed class TextWindowCursor
{
    public int Column { get; set; }
    public int Row { get; set; }
}

/// <summary>
/// Places text as textrend.pas:DisplayMessageWindow (lines 331-414) prints
/// it: word by word from the shared text cursor, wrapping at the window's
/// right column. It keeps the cursor, so a call can continue on the row an
/// earlier call left, and prints the source's spaces as they are. The one
/// word-wrap of both games: <see cref="MessageWindow"/> and
/// <see cref="TextWindowLayout"/> lay their text out here.
/// </summary>
public static class TextWindowFlow
{
    private static readonly char[] BreakCharacters =
        ['!', ',', '-', '.', ':', ';', '?'];

    /// <summary>
    /// Lays out <paramref name="source"/> in the window from
    /// (<paramref name="left"/>, <paramref name="top"/>) to
    /// (<paramref name="right"/>, <paramref name="bottom"/>), moving
    /// <paramref name="cursor"/> as the source does.
    /// </summary>
    /// <returns>The printed runs, in order. The page breaks are dropped; <see cref="FlowPages"/> keeps them.</returns>
    public static IReadOnlyList<TextWindowRun> Flow(
        string source,
        int left,
        int top,
        int right,
        int bottom,
        bool clearFirst,
        TextWindowCursor cursor) =>
        [.. FlowPages(source, left, top, right, bottom, clearFirst, cursor).SelectMany(page => page.Runs)];

    /// <summary>
    /// As <see cref="Flow"/>, split where the text runs past the bottom and the source waits for a key.
    /// </summary>
    /// <returns>The pages in order; none for an empty text.</returns>
    public static IReadOnlyList<TextWindowPage> FlowPages(
        string source,
        int left,
        int top,
        int right,
        int bottom,
        bool clearFirst,
        TextWindowCursor cursor)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(cursor);
        var pages = new List<TextWindowPage>();
        var runs = new List<TextWindowRun>();
        var clearPage = false;
        // Lines 356-363: a cursor outside the window, or a clear, starts
        // at the top left.
        if (clearFirst ||
            cursor.Column < left || cursor.Column > right ||
            cursor.Row < top || cursor.Row > bottom)
        {
            cursor.Column = left;
            cursor.Row = top;
        }
        var length = source.Length;
        if (length == 0)
        {
            return pages;
        }

        // The source indexes its string from 1.
        char At(int index) => source[index - 1];
        bool IsBreak(int index) => BreakCharacters.Contains(At(index));

        var runColumn = cursor.Column;
        var runRow = cursor.Row;
        var run = new System.Text.StringBuilder();
        var sourceIndex = 1;

        void Flush()
        {
            if (run.Length > 0)
            {
                runs.Add(new(runColumn, runRow, run.ToString()));
                run.Clear();
            }
        }

        // PrintCharInWindow, lines 344-352.
        void Print(int lineEnd)
        {
            while (sourceIndex <= lineEnd)
            {
                if (run.Length == 0)
                {
                    runColumn = cursor.Column;
                    runRow = cursor.Row;
                }
                run.Append(At(sourceIndex));
                sourceIndex++;
                cursor.Column++;
            }
        }

        do
        {
            // Lines 377-384: the next word, its leading and trailing break
            // characters, and the one space that ends it.
            var lineEnd = sourceIndex;
            while (lineEnd < length && IsBreak(lineEnd))
            {
                lineEnd++;
            }
            while (lineEnd < length && !IsBreak(lineEnd) && At(lineEnd) != ' ')
            {
                lineEnd++;
            }
            if (At(lineEnd) != ' ')
            {
                while (lineEnd + 1 < length && IsBreak(lineEnd + 1))
                {
                    lineEnd++;
                }
            }
            if (lineEnd - sourceIndex + cursor.Column > right)
            {
                // SOURCE DEFECT: textrend.pas:386-389 means to print a word
                // that fits but for its trailing space without it, but the
                // test for "= lrCol" sits under "> lrCol" (line 385) and is
                // never true, so such a word always wraps. Kept as dead
                // code here too.
                if (lineEnd - sourceIndex + cursor.Column == right &&
                    At(lineEnd) == ' ')
                {
                    Print(lineEnd - 1);
                }
                Flush();
                cursor.Column = left;
                cursor.Row++;
                // FindNewIndex, lines 354-358.
                while (sourceIndex < length && At(sourceIndex) == ' ')
                {
                    sourceIndex++;
                }
                if (cursor.Row > bottom && sourceIndex < length)
                {
                    // textrend.pas:395-401: "Press any key to continue",
                    // then the window is cleared and the text goes on from
                    // its top.
                    pages.Add(new(clearPage, runs));
                    runs = [];
                    clearPage = true;
                    cursor.Column = left;
                    cursor.Row = top;
                }
                Print(lineEnd);
            }
            else
            {
                Print(lineEnd);
            }
        }
        while (sourceIndex <= length);
        Flush();
        // Lines 408-411.
        if (cursor.Column > right)
        {
            cursor.Column = left;
            cursor.Row++;
        }
        pages.Add(new(clearPage, runs));
        return pages;
    }
}
