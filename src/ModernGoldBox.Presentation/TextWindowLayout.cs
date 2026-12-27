namespace ModernGoldBox.Presentation;

/// <summary>
/// The lines a text wraps to in a window of a given width, laid out by <see cref="TextWindowFlow"/> (textrend.pas:DisplayMessageWindow),
/// for the hosts that draw whole lines and keep no text cursor.
/// </summary>
public sealed class TextWindowLayout
{
    public IReadOnlyList<string> Wrap(string source, int width)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
        var runs = TextWindowFlow.Flow(source, 0, 0, width - 1, int.MaxValue, true, new TextWindowCursor());
        // Trailing spaces are not part of a line. A word wider than the window, which no game text has, is cut into window widths.
        return [.. runs.Select(run => run.Text.TrimEnd(' ')).SelectMany(line => line.Chunk(width)).Select(chunk => new string(chunk))];
    }
}
