namespace ChampionsOfKrynn.Presentation.Temple;

/// <summary>
/// What the message window (columns 1-38, rows 17-22) shows: a creature
/// message puts the name on row 18 and the text from row 19
/// (charhlp.pas:PrintCreatureMessage, lines 985-990); a plain message
/// starts on row 17 (textrend.pas:DisplayMessageWindow).
/// </summary>
/// <param name="CreatureName">The name above the text, or null.</param>
/// <param name="CreatureInPlay">
/// False draws the name light red, else light cyan
/// (charhlp.pas:DisplayCreatureName, lines 1008-1014).
/// </param>
/// <param name="Text">The wrapped text, drawn light green.</param>
/// <param name="CreatureReadyToTrain">Draws the name light magenta.</param>
public sealed record TempleMessageWindow(
    string? CreatureName,
    bool CreatureInPlay,
    string Text,
    bool CreatureReadyToTrain = false)
{
    public const int Left = 1;
    public const int Right = 38;
    public const int Bottom = 22;

    public int FirstTextRow => CreatureName is null ? 17 : 19;
}
