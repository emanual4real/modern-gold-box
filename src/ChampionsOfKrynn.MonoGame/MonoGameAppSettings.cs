namespace ChampionsOfKrynn.MonoGame;

public sealed class MonoGameAppSettings
{
    public ScreenshotSettings Screenshots { get; init; } = new();
    public SaveSettings Saves { get; init; } = new();
    /// <summary>Each game's content directory, by game id.</summary>
    public Dictionary<string, string> GameContent { get; init; } = new();
    public DeveloperSettings Developer { get; init; } = new();
    public SoundSettings Sound { get; init; } = new();
}

public sealed class ScreenshotSettings
{
    /// <summary>Where F12 saves PNG screenshots, relative to the settings file.</summary>
    public string? Directory { get; init; }
}
