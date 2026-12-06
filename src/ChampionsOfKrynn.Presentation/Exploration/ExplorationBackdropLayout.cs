namespace ChampionsOfKrynn.Presentation.Exploration;

public sealed record ExplorationBackdropLayout(
    int Width,
    int Height,
    int SkyHeight,
    int HorizonHeight,
    int FloorHeight)
{
    public static ExplorationBackdropLayout Ega { get; } =
        new(88, 88, 44, 2, 42);
}
