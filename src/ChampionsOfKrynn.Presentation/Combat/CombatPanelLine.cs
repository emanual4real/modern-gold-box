namespace ChampionsOfKrynn.Presentation.Combat;

/// <summary>
/// Text drawn on the combat side panel at a character cell, in an EGA
/// colour (10 LightGreen, 11 LightCyan, 12 LightRed, 14 Yellow).
/// </summary>
public sealed record CombatPanelLine(
    int Column,
    int Row,
    byte Color,
    string Text);
