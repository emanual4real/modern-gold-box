namespace ModernGoldBox.Formats;

public sealed record PictureFrameMask(
    byte[] Pixels,
    bool[] Transparent);
