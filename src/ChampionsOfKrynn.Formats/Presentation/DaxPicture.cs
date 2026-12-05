namespace ChampionsOfKrynn.Formats.Presentation;

public sealed record DaxPicture(
    int Height,
    int Width,
    int OriginX,
    int OriginY,
    IReadOnlyList<byte[]> Frames)
{
    public int PixelWidth => checked(Width * 8);
}
