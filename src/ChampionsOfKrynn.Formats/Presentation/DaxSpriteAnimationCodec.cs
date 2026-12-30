using ModernGoldBox.Formats;

namespace ChampionsOfKrynn.Formats.Presentation;

/// <summary>
/// One frame of a 3D encounter sprite: its size (Width in eight-pixel
/// cells, Height in scanlines), its origin in view character cells, and
/// its masked pixels.
/// </summary>
public sealed record DaxSpriteFrame(
    int Height,
    int Width,
    int OriginX,
    int OriginY,
    PictureFrameMask Image)
{
    public int PixelWidth => checked(Width * 8);
}

/// <summary>A SPRIT animation: frame N is the monster at view distance N.</summary>
public sealed record DaxSpriteAnimation(IReadOnlyList<DaxSpriteFrame> Frames);

/// <summary>
/// Reads a SPRIT&lt;disk&gt;.DAX entry as portrait.pas:LoadAnimation does
/// with transparency 1 (lines 104-186): every frame has its own size and
/// origin, color 0 is transparent (blit.pas:ExpandPicFrames), and
/// afterwards color 13 is drawn black (gdconsts.pas, remapToColors,
/// lines 316-320; portrait.pas, lines 174-175). SPRIT is not a delta
/// archive, so frames are not XORed against the first (line 128).
/// </summary>
public sealed class DaxSpriteAnimationCodec
{
    private const int MaximumEntryLength = 65535;
    private const byte TransparentColor = 0;

    private readonly DaxArchiveCodec dax = new();

    public DaxSpriteAnimation Read(
        ReadOnlySpan<byte> archive,
        byte entryId)
    {
        var data = dax.ReadEntry(archive, entryId, MaximumEntryLength).Data;
        if (data.Length == 0 || data[0] is 0 or > 8)
        {
            throw new InvalidDataException(
                $"DAX sprite entry {entryId} has an invalid frame count.");
        }

        return new(SpriteAnimationCodec.Read(data, requireExactLength: true)
            .Select(frame => new DaxSpriteFrame(
                frame.Height, frame.Width, frame.OriginX, frame.OriginY, Mask(frame.Frames[0])))
            .ToArray());
    }

    // The mask comes first (ExpandPicFrames), the remap after it (RemapPic),
    // so a remapped 13 is an opaque black.
    private static PictureFrameMask Mask(byte[] colors) => new(
        colors.Select(color => color == 13 ? (byte)0 : color).ToArray(),
        colors.Select(color => color == TransparentColor).ToArray());
}
