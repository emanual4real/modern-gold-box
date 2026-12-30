namespace PoolsOfDarkness.Formats.Graphics;

/// <summary>A Pools of Darkness picture: 256-color frames and the slice of the palette the block carries.</summary>
/// <param name="Height">Height in pixels.</param>
/// <param name="WidthCells">Width in 8-pixel cells.</param>
/// <param name="FirstColor">Palette index of the first color in <paramref name="Palette"/>.</param>
/// <param name="Palette">Red, green, blue per color, as 6-bit VGA DAC values.</param>
/// <param name="ColorTable">One byte per two colors. The loader unpacks its nibbles into a per-color table that the
/// non-VGA pixel conversions read.</param>
/// <param name="Frames">One byte per pixel, row by row, each a palette index.</param>
public sealed record PoolsPicture(
    int Height,
    int WidthCells,
    int OriginX,
    int OriginY,
    int FirstColor,
    byte[] Palette,
    byte[] ColorTable,
    IReadOnlyList<byte[]> Frames)
{
    public int Width => WidthCells * 8;

    public int ColorCount => Palette.Length / 3;
}

/// <summary>An animated picture (PIC and SPRIT archives).</summary>
/// <param name="KeyFrame">The frame the others are stored as differences from.</param>
/// <param name="RepeatFrom">The frame shown after the last one.</param>
/// <param name="Delays">Per frame. The game multiplies each by ten before comparing it with the elapsed time.</param>
public sealed record PoolsAnimation(PoolsPicture Picture, int KeyFrame, int RepeatFrom, IReadOnlyList<byte> Delays)
{
    /// <summary>A frame with this delay is the last one shown (ovl27).</summary>
    public const byte StopDelay = 99;
}
