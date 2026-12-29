using ModernGoldBox.Scripting;
using ChampionsOfKrynn.Formats.Scripting;
using ModernGoldBox.Presentation;

namespace ChampionsOfKrynn.Presentation.Exploration;

/// <summary>
/// The ENCOUNTER MENU's message window (eclvm.pas:EclEncounter, lines
/// 1276-1309): the window from column 1, row 17 to column 38, row 22.
/// </summary>
public static class EclEncounterMessageWindow
{
    private const int Left = 1;
    private const int Top = 17;
    private const int Right = 38;
    private const int Bottom = 22;
    private const int Width = Right - Left + 1;
    private const int Height = Bottom - Top + 1;

    private static readonly TextWindowLayout Layout = new();

    /// <summary>
    /// The window after one pass types <paramref name="message"/> over
    /// <paramref name="previous"/>. In the 3D view the window is cleared
    /// first (line 1277), so it shows the message alone. Outside it
    /// clearW is false, so line 1309 types the message from row 17,
    /// column 1 (lines 1278-1279) over what the window showed, and the
    /// characters it does not reach stay. An empty message also leaves
    /// the window as it was (line 1308).
    /// </summary>
    /// <returns>
    /// The window's rows, one per line, as the exploration screens draw
    /// <see cref="ExplorationSession.SceneText"/>.
    /// </returns>
    public static string Compose(
        string message,
        string previous,
        bool view3d)
    {
        ArgumentNullException.ThrowIfNull(message);
        ArgumentNullException.ThrowIfNull(previous);
        if (view3d || message.Length == 0)
        {
            return EncounterMenu.WindowText(message, previous);
        }

        // What the window showed: the screens lay SceneText out in rows of
        // 38 from column 1, row 17, six rows deep.
        var rows = previous
            .Split('\n')
            .SelectMany(paragraph => Layout.Wrap(paragraph, Width))
            .Take(Height)
            .Select(row => row.PadRight(Width).ToCharArray())
            .ToList();
        var cursor = new TextWindowCursor { Column = Left, Row = Top };
        foreach (var run in TextWindowFlow.Flow(
                     message,
                     Left,
                     Top,
                     Right,
                     Bottom,
                     clearFirst: false,
                     cursor))
        {
            var row = run.Row - Top;
            if (row >= Height)
            {
                // Unimplemented: textrend.pas:DisplayMessageWindow, lines
                // 395-401 pause and clear a full window and go on from its
                // top (TextWindowFlow does not); an ENCOUNTER message of
                // more than six rows is cut here.
                break;
            }
            while (rows.Count <= row)
            {
                rows.Add(new string(' ', Width).ToCharArray());
            }
            for (var index = 0; index < run.Text.Length; index++)
            {
                var column = run.Column - Left + index;
                if (column < Width)
                {
                    rows[row][column] = run.Text[index];
                }
            }
        }
        // PORT DEFECT: the screens type SceneText from its start whenever
        // it changes, so the characters left from the earlier text are
        // retyped with the message; the source types only the message
        // (textrend.pas:PrintCharInWindow, lines 344-352). A row the
        // message starts with a space (the source skips leading spaces only
        // after a wrap, lines 354-358, 392) loses that space when the
        // screens lay the row out again.
        return string.Join(
            '\n',
            rows.Select(row => new string(row).TrimEnd()));
    }
}
