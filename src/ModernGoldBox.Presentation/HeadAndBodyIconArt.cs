using ModernGoldBox.Formats;

namespace ModernGoldBox.Presentation;

/// <summary>
/// A character's combat icon from the CHEAD and CBODY pictures (DKK saveload.pas:LoadCharIconAnim 241-281 and
/// MergeIcon; PoR OVL17.PAS:150-235, BuildCharacterIcon), and the pictures of the shared <see cref="IconEditor"/>.
/// </summary>
/// <param name="readArchive">The bytes of a game data file.</param>
/// <param name="backingEntry">The COMSPR entry drawn behind each pose in the editor.</param>
public sealed class HeadAndBodyIconArt(Func<string, byte[]> readArchive, byte backingEntry) : IIconEditorArt
{
    // The six icon colors of the pictures; each has a second one 8 higher.
    private static readonly byte[] ColorSlots = [1, 2, 3, 4, 6, 7];

    public byte MaximumHead => 13;

    public byte MaximumBody => 31;

    public IconImage[]? LoadIcon(byte head, byte body, byte size, IReadOnlyList<byte> colors)
    {
        try
        {
            return Compose(head, body, size, colors);
        }
        catch (Exception exception) when (IsMissing(exception))
        {
            return null;
        }
    }

    public IconImage? LoadBacking()
    {
        try
        {
            return Picture("COMSPR.DAX", backingEntry);
        }
        catch (Exception exception) when (IsMissing(exception))
        {
            return null;
        }
    }

    /// <summary>
    /// The ready and the action pose: the head and body (entry head or body, +64 for the large size, +128 for the action)
    /// merged with an OR, color 8 turned to black, and with <paramref name="colors"/> each of the six icon colors
    /// repainted (low nibble for its color, high nibble for the color + 8).
    /// </summary>
    // PORT DEFECT: DKK saveload.pas:254-258 draws a CGA icon without the color 8 remap; there is no CGA mode here.
    public IconImage[] Compose(byte head, byte body, byte size, IReadOnlyList<byte>? colors)
    {
        var offset = size == 2 ? 64 : 0;
        var heads = readArchive("CHEAD.DAX");
        var bodies = readArchive("CBODY.DAX");
        var codec = new DaxPictureCodec();
        var poses = new IconImage[2];
        for (var pose = 0; pose < 2; pose++)
        {
            var headPicture = codec.Read(heads, (byte)(head + offset + pose * 128));
            var bodyPicture = codec.Read(bodies, (byte)(body + offset + pose * 128));
            var pixels = bodyPicture.Frames[0].ToArray();
            var overlay = headPicture.Frames[0];
            for (var index = 0; index < pixels.Length && index < overlay.Length; index++)
            {
                pixels[index] |= overlay[index];
            }
            poses[pose] = new IconImage(bodyPicture.PixelWidth, bodyPicture.Height, Recolor(pixels, colors));
        }
        return poses;
    }

    /// <summary>A picture's first frame as an icon is drawn, or null when the archive has no such entry.</summary>
    public IconImage? Picture(string archiveName, byte entry)
    {
        var archive = readArchive(archiveName);
        var codec = new DaxArchiveCodec();
        if (codec.TryGetEntry(codec.Read(archive), entry) is null)
        {
            return null;
        }
        var picture = new DaxPictureCodec().Read(archive, entry);
        return new IconImage(picture.PixelWidth, picture.Height, Recolor(picture.Frames[0], null));
    }

    /// <summary>
    /// Color 0 made transparent and color 8 black; the six icon colors are repainted after that, on the colors it left
    /// (DKK saveload.pas:263-272).
    /// </summary>
    public static byte[] Recolor(byte[] pixels, IReadOnlyList<byte>? colors)
    {
        ArgumentNullException.ThrowIfNull(pixels);
        var table = new byte[16];
        for (var index = 0; index < 16; index++)
        {
            table[index] = (byte)(index == 8 ? 0 : index);
        }
        if (colors is not null)
        {
            for (var slot = 0; slot < ColorSlots.Length && slot < colors.Count; slot++)
            {
                table[ColorSlots[slot]] = (byte)(colors[slot] & 0x0F);
                table[ColorSlots[slot] + 8] = (byte)((colors[slot] & 0xF0) >> 4);
            }
        }
        var result = new byte[pixels.Length];
        for (var index = 0; index < pixels.Length; index++)
        {
            result[index] = pixels[index] == 0 ? IconImage.Transparent : table[pixels[index] & 0x0F];
        }
        return result;
    }

    private static bool IsMissing(Exception exception) => exception is
        KeyNotFoundException or InvalidDataException or IndexOutOfRangeException or FileNotFoundException;
}
