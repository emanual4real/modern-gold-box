namespace ModernGoldBox.Presentation;

public sealed class TextWindowPager
{
    private readonly TextWindowLayout layout = new();
    private readonly int width;
    private readonly int height;
    private string text = string.Empty;
    private IReadOnlyList<string> lines = [];
    private int page;

    public TextWindowPager(
        int width,
        int height)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(
            width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(
            height);
        this.width = width;
        this.height = height;
    }

    public int PageCount =>
        lines.Count == 0
            ? 1
            : checked((lines.Count + height - 1) /
                height);

    public string CurrentPage =>
        string.Join(
            "\n",
            lines
                .Skip(page * height)
                .Take(height));

    public bool HasMorePages =>
        page + 1 < PageCount;

    public bool Write(
        string value,
        bool clearFirst = false)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (clearFirst)
        {
            Clear();
        }
        text += BoundaryBreak(value) + value;
        Rebuild();
        return HasMorePages;
    }

    /// <summary>
    /// textrend.pas:DisplayMessageWindow, lines 372-394, measures each word
    /// of a message against the cursor, so a message that continues the
    /// last row with no space between them (a script printing "...PURCHASE"
    /// and then "EQUIPMENT ...") starts a new row when its first word does
    /// not fit, and otherwise continues the row as typed. Wrapping the
    /// joined text would glue the two words into one.
    /// </summary>
    private string BoundaryBreak(string value)
    {
        if (text.Length == 0 ||
            value.Length == 0 ||
            text[^1] is ' ' or '\n' ||
            value[0] == ' ')
        {
            return string.Empty;
        }

        var wordLength = value.IndexOf(' ') is var space and >= 0
            ? space
            : value.Length;
        var lastRow = lines.Count > 0
            ? lines[^1].Length
            : 0;
        return lastRow + wordLength > width
            ? "\n"
            : string.Empty;
    }

    /// <summary>
    /// eclvm.pas:EclPrintReturn, lines 1602-1613, moves the cursor down one
    /// row. textrend.pas:DisplayMessageWindow has already moved it down
    /// after a message that filled its last row, so that leaves an empty
    /// row.
    /// </summary>
    public bool NewLine()
    {
        var rowFull = text.Length > 0 &&
            text[^1] != '\n' &&
            lines[^1].Length == width;
        text += rowFull ? "\n\n" : "\n";
        Rebuild();
        return HasMorePages;
    }

    public bool Advance()
    {
        if (!HasMorePages)
        {
            return false;
        }
        page++;
        return true;
    }

    public void Clear()
    {
        text = string.Empty;
        lines = [];
        page = 0;
    }

    private void Rebuild()
    {
        var rebuilt = new List<string>();
        foreach (var paragraph in text.Split('\n'))
        {
            if (paragraph.Length == 0)
            {
                rebuilt.Add(string.Empty);
                continue;
            }
            rebuilt.AddRange(
                layout.Wrap(
                    paragraph,
                    width));
        }
        lines = rebuilt;
        if (page >= PageCount)
        {
            page = PageCount - 1;
        }
    }
}
