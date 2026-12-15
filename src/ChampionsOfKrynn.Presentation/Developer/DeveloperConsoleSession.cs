using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Developer;

namespace ChampionsOfKrynn.Presentation.Developer;

// Developer tool: not present in the Pascal source; gated like cmpStr
// (modeinit.pas:10). The in-game console wraps the shared developer command
// layer with an input line, command history and scrollback. It has no
// rendering or keyboard dependencies so it can be tested headless.
public sealed class DeveloperConsoleSession
{
    public const int MaximumInputLength = 120;
    public const int MaximumScrollback = 300;
    public const int MaximumHistory = 50;
    public const string Prompt = "> ";

    private readonly DeveloperCommandExecutor executor;
    private readonly Func<Party?> party;
    private readonly string unavailableMessage;
    private readonly List<string> scrollback = [];
    private readonly List<string> history = [];
    private int historyIndex = -1;
    private string draft = string.Empty;

    public DeveloperConsoleSession(
        DeveloperCommandExecutor executor,
        Func<Party?> party,
        string unavailableMessage = "No party is available here.")
    {
        ArgumentNullException.ThrowIfNull(executor);
        ArgumentNullException.ThrowIfNull(party);
        this.executor = executor;
        this.party = party;
        this.unavailableMessage = unavailableMessage;
        scrollback.Add("Developer console. Type help; ` closes.");
    }

    public bool IsOpen { get; private set; }

    public string Input { get; private set; } = string.Empty;

    public IReadOnlyList<string> Scrollback => scrollback;

    public IReadOnlyList<string> History => history;

    /// <summary>Wrapped lines hidden below the bottom of the view.</summary>
    public int ScrollOffset { get; private set; }

    /// <summary>Counts commands that changed the party.</summary>
    public int ChangeCount { get; private set; }

    public void Open()
    {
        IsOpen = true;
    }

    public void Close()
    {
        IsOpen = false;
    }

    public void Toggle()
    {
        IsOpen = !IsOpen;
    }

    public void Type(char character)
    {
        // The backtick and tilde share the toggle key, so they never reach
        // the input line.
        if (!IsOpen ||
            character is '`' or '~' ||
            character < ' ' ||
            character > '~' ||
            Input.Length >= MaximumInputLength)
        {
            return;
        }
        Input += character;
        historyIndex = -1;
    }

    public void Backspace()
    {
        if (IsOpen && Input.Length > 0)
        {
            Input = Input[..^1];
        }
    }

    public void ClearInput()
    {
        if (IsOpen)
        {
            Input = string.Empty;
            historyIndex = -1;
        }
    }

    public void HistoryPrevious()
    {
        if (!IsOpen || history.Count == 0)
        {
            return;
        }
        if (historyIndex < 0)
        {
            draft = Input;
            historyIndex = history.Count - 1;
        }
        else if (historyIndex > 0)
        {
            historyIndex--;
        }
        Input = history[historyIndex];
    }

    public void HistoryNext()
    {
        if (!IsOpen || historyIndex < 0)
        {
            return;
        }
        if (historyIndex < history.Count - 1)
        {
            historyIndex++;
            Input = history[historyIndex];
        }
        else
        {
            historyIndex = -1;
            Input = draft;
        }
    }

    public void ScrollUp(int lines)
    {
        ScrollOffset += Math.Max(0, lines);
    }

    public void ScrollDown(int lines)
    {
        ScrollOffset = Math.Max(0, ScrollOffset - Math.Max(0, lines));
    }

    public DeveloperCommandResult? Submit()
    {
        if (!IsOpen)
        {
            return null;
        }
        var line = Input.Trim();
        Input = string.Empty;
        historyIndex = -1;
        draft = string.Empty;
        ScrollOffset = 0;
        if (line.Length == 0)
        {
            return null;
        }
        if (history.Count == 0 ||
            !string.Equals(history[^1], line, StringComparison.Ordinal))
        {
            history.Add(line);
            if (history.Count > MaximumHistory)
            {
                history.RemoveAt(0);
            }
        }

        var verb = line.Split(' ', 2)[0];
        if (string.Equals(verb, "clear", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(verb, "cls", StringComparison.OrdinalIgnoreCase))
        {
            scrollback.Clear();
            return DeveloperCommandResult.Info([]);
        }
        if (string.Equals(verb, "close", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(verb, "exit", StringComparison.OrdinalIgnoreCase))
        {
            IsOpen = false;
            return DeveloperCommandResult.Info([]);
        }

        Append(Prompt + line);
        var target = party();
        DeveloperCommandResult result;
        if (target is null)
        {
            result = DeveloperCommandResult.Failure(unavailableMessage);
        }
        else
        {
            result = executor.Execute(target, line);
            if (result.Changed)
            {
                ChangeCount++;
            }
        }
        foreach (var output in result.Lines)
        {
            Append(output);
        }
        return result;
    }

    /// <summary>
    /// Returns the wrapped scrollback lines that fit in <paramref name="rows"/>
    /// rows of <paramref name="width"/> columns, ending
    /// <see cref="ScrollOffset"/> lines above the newest line. The offset is
    /// clamped so the view never scrolls past the oldest line.
    /// </summary>
    public IReadOnlyList<string> VisibleLines(int rows, int width)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(rows);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        var wrapped = scrollback.SelectMany(line => Wrap(line, width)).ToList();
        ScrollOffset = Math.Min(ScrollOffset, Math.Max(0, wrapped.Count - rows));
        var end = wrapped.Count - ScrollOffset;
        var start = Math.Max(0, end - rows);
        return wrapped.GetRange(start, end - start);
    }

    /// <summary>
    /// Returns the tail of the prompt and input that fits in
    /// <paramref name="width"/> columns, leaving room for the cursor.
    /// </summary>
    public string InputLine(int width)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        var text = Prompt + Input;
        return text.Length < width ? text : text[^(width - 1)..];
    }

    public static IEnumerable<string> Wrap(string line, int width)
    {
        ArgumentNullException.ThrowIfNull(line);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        if (line.Length == 0)
        {
            yield return string.Empty;
            yield break;
        }
        var remaining = line;
        while (remaining.Length > width)
        {
            var split = remaining.LastIndexOf(' ', width);
            if (split <= 0)
            {
                split = width;
            }
            yield return remaining[..split];
            remaining = remaining[split..].TrimStart(' ');
        }
        if (remaining.Length > 0)
        {
            yield return remaining;
        }
    }

    private void Append(string line)
    {
        scrollback.Add(line);
        if (scrollback.Count > MaximumScrollback)
        {
            scrollback.RemoveRange(0, scrollback.Count - MaximumScrollback);
        }
    }
}
