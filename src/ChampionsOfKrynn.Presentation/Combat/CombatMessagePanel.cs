using ModernGoldBox.Presentation;

namespace ChampionsOfKrynn.Presentation.Combat;

/// <summary>
/// The combat message area, columns 23-38 and rows 10-21, as the source
/// text routines change it (charhlp.pas PrintCreatureMessage,
/// DisplayCreatureName and ClearMessageWindow; textrend.pas
/// DisplayString and DisplayMessageWindow).
/// </summary>
public sealed class CombatMessagePanel
{
    public const int Left = 23;
    public const int Right = 38;
    public const int Top = 10;
    public const int Bottom = 21;
    public const byte LightGreen = 10;
    public const byte LightCyan = 11;
    public const byte LightRed = 12;
    public const byte Yellow = 14;

    private readonly List<CombatPanelLine> lines = [];
    private readonly TextWindowLayout layout = new();

    public IReadOnlyList<CombatPanelLine> Snapshot() => [.. lines];

    /// <summary>
    /// charhlp.pas:996-1002 ClearMessageWindow (combat): rows 10-21.
    /// </summary>
    public void Clear() => ClearFrom(Top);

    /// <summary>Border.ClearBox(23, row, 38, 21).</summary>
    public void ClearFrom(int row) =>
        lines.RemoveAll(line => line.Row >= row && line.Row <= Bottom);

    /// <summary>
    /// charhlp.pas:1004-1018 DisplayCreatureName colour: LightRed out of
    /// play, Yellow for the enemy side in combat, else LightCyan, or
    /// LightMagenta when ready to train (see CreatureNameColor).
    /// </summary>
    public static byte NameColor(
        bool inPlay,
        bool enemy,
        bool readyToTrain = false) =>
        Characters.CreatureNameColor.For(inPlay, enemy, readyToTrain);

    /// <summary>
    /// charhlp.pas:1004-1018 DisplayCreatureName at column 23.
    /// </summary>
    public void WriteName(int row, string name, byte color) =>
        Write(row, color, name);

    /// <summary>
    /// textrend.pas DisplayString at column 23 in LightGreen.
    /// </summary>
    public void WriteString(int row, string text) =>
        Write(row, LightGreen, text);

    /// <summary>
    /// textrend.pas:331 DisplayMessageWindow with clearFirst over columns
    /// 23-38 and rows <paramref name="top"/> to <paramref name="bottom"/>:
    /// clears the window, word-wraps the text in LightGreen, and returns
    /// the cursor row it leaves (curRow), <paramref name="top"/> for empty
    /// text.
    /// </summary>
    /// <remarks>
    /// Text past <paramref name="bottom"/> is dropped; the source instead
    /// pauses with "Press any key to continue" and restarts at the top.
    /// The combat messages built here fit their windows.
    /// </remarks>
    public int WriteWindow(int top, int bottom, string text)
    {
        lines.RemoveAll(line => line.Row >= top && line.Row <= bottom);
        var row = top;
        foreach (var wrapped in layout.Wrap(text, Right - Left + 1))
        {
            if (row > bottom)
            {
                break;
            }
            Write(row++, LightGreen, wrapped);
        }
        return Math.Max(top, row - 1);
    }

    /// <summary>
    /// charhlp.pas:973-994 PrintCreatureMessage (combat): clears rows
    /// <paramref name="row"/>-21, prints the name on
    /// <paramref name="row"/> and the message in the window below it to
    /// row 21. Returns the cursor row the message leaves (curRow).
    /// </summary>
    public int PrintCreatureMessage(
        int row,
        string name,
        byte nameColor,
        string message)
    {
        ClearFrom(row);
        WriteName(row, name, nameColor);
        return WriteWindow(row + 1, Bottom, message);
    }

    private void Write(int row, byte color, string text)
    {
        if (row < Top || row > Bottom)
        {
            return;
        }
        lines.Add(new(
            Left,
            row,
            color,
            text.Length > Right - Left + 1
                ? text[..(Right - Left + 1)]
                : text));
    }
}
