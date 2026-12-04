namespace ChampionsOfKrynn.Core.Magic;

public sealed record SpellSelectionMenu(
    SpellSelectionMode Mode,
    string Prompt,
    string Title,
    byte BottomRow,
    bool AddExit,
    bool Redraw,
    int Index);
