namespace ChampionsOfKrynn.Presentation.MainMenu;

/// <summary>
/// One line of a menucore.pas:MenuVertical list: its text as drawn, and
/// whether it is a label (inUse set), drawn in the query color and never
/// highlighted.
/// </summary>
public sealed record LabeledVerticalMenuMember(
    string Text,
    bool IsLabel);
