namespace ChampionsOfKrynn.Formats.Presentation;

public sealed record PictureFrameMask(
    byte[] Pixels,
    bool[] Transparent);
