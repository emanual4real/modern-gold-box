namespace ChampionsOfKrynn.MonoGame;

public sealed class MonoGameAppSettings
{
    public SaveSettings Saves { get; init; } = new();
    /// <summary>Each game's content directory, by game id.</summary>
    public Dictionary<string, string> GameContent { get; init; } = new();
    public DeveloperSettings Developer { get; init; } = new();
    public SoundSettings Sound { get; init; } = new();
}
