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
        text += value;
        Rebuild();
        return HasMorePages;
    }

    public bool NewLine()
    {
        text += "\n";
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
