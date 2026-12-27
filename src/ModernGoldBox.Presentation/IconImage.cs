namespace ModernGoldBox.Presentation;

/// <summary>A combat icon pose: width and height in pixels, and the colors with <see cref="Transparent"/> where nothing is drawn.</summary>
public sealed record IconImage(int Width, int Height, byte[] Pixels)
{
    public const byte Transparent = 255;
}
