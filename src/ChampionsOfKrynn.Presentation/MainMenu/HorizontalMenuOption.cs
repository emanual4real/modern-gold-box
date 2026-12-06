namespace ChampionsOfKrynn.Presentation.MainMenu;

public sealed record HorizontalMenuOption(
    int Start,
    int Length,
    char Hotkey,
    string Text);
