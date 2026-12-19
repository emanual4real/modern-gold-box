namespace ChampionsOfKrynn.MonoGame;

public sealed class MonoGameAppSettings
{
    public SaveSettings Saves { get; init; } = new();
    public GameContentSettings GameContent { get; init; } = new();
    public DeveloperSettings Developer { get; init; } = new();
    public SoundSettings Sound { get; init; } = new();
}
