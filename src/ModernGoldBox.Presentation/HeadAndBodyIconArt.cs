using ModernGoldBox.Formats;

namespace ModernGoldBox.Presentation;

/// <summary>
/// A character's combat icon from the CHEAD and CBODY pictures (CoK and DKK saveload.pas:LoadCharIconAnim and MergeIcon;
/// PoR OVL17.PAS:150-235, BuildCharacterIcon), and the pictures of the shared <see cref="IconEditor"/>.
/// </summary>
/// <param name="head">The CHEAD picture of an entry, or null for a game without them loaded.</param>
/// <param name="body">The CBODY picture of an entry, likewise.</param>
/// <param name="backing">The square drawn behind each pose in the editor.</param>
public sealed class HeadAndBodyIconArt(
    Func<byte, DaxPicture>? head, Func<byte, DaxPicture>? body, Func<IconImage?> backing) : IIconEditorArt
{
    // The six icon colors of the pictures; each has a second one 8 higher.
    private static readonly byte[] ColorSlots = [1, 2, 3, 4, 6, 7];

    public byte MaximumHead => 13;

    public byte MaximumBody => 31;

    /// <summary>The pictures from CHEAD.DAX and CBODY.DAX, over an entry of COMSPR.DAX.</summary>
    /// <param name="readArchive">The bytes of a game data file.</param>
    public static HeadAndBodyIconArt FromArchives(Func<string, byte[]> readArchive, byte backingEntry)
    {
        var codec = new DaxPictureCodec();
        return new(
            entry => codec.Read(readArchive("CHEAD.DAX"), entry),
            entry => codec.Read(readArchive("CBODY.DAX"), entry),
            () => ArchivePicture(readArchive, "COMSPR.DAX", backingEntry));
    }

    /// <summary>A picture's first frame as an icon is drawn, or null when the archive has no such entry.</summary>
    public static IconImage? ArchivePicture(Func<string, byte[]> readArchive, string archiveName, byte entry)
    {
        ArgumentNullException.ThrowIfNull(readArchive);
        var archive = readArchive(archiveName);
        var codec = new DaxArchiveCodec();
        return codec.TryGetEntry(codec.Read(archive), entry) is null
            ? null
            : Merge(new DaxPictureCodec().Read(archive, entry), null, null);
    }

    public IconImage[]? LoadIcon(byte headIndex, byte bodyIndex, byte size, IReadOnlyList<byte> colors)
    {
        if (head is null || body is null)
        {
            return null;
        }
        try
        {
            return Compose(headIndex, bodyIndex, size, colors);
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
            return backing();
        }
        catch (Exception exception) when (IsMissing(exception))
        {
            return null;
        }
    }

    /// <summary>The CHEAD or CBODY entry of a head or body: +64 for the large size (2), +128 for the action pose.</summary>
    public static byte PictureEntry(byte index, byte size, bool action) =>
        checked((byte)(index + (size == 2 ? 64 : 0) + (action ? 128 : 0)));

    /// <summary>
    /// The ready and the action pose: the head and body (<see cref="PictureEntry"/>), merged and recolored.
    /// </summary>
    public IconImage[] Compose(byte headIndex, byte bodyIndex, byte size, IReadOnlyList<byte>? colors)
    {
        if (head is null || body is null)
        {
            throw new InvalidOperationException("The head and body pictures are not loaded.");
        }
        var poses = new IconImage[2];
        for (var pose = 0; pose < 2; pose++)
        {
            poses[pose] = Merge(
                body(PictureEntry(bodyIndex, size, pose == 1)), head(PictureEntry(headIndex, size, pose == 1)), colors);
        }
        return poses;
    }

    /// <summary>
    /// A head ORed into a body, color 8 turned to black, and with <paramref name="colors"/> each of the six icon colors
    /// repainted (low nibble for its color, high nibble for the color + 8). With no head, a picture drawn the same way.
    /// </summary>
    // PORT DEFECT: CoK and DKK saveload.pas:LoadCharIconAnim draw a CGA icon without the color 8 remap; there is no CGA
    // mode here.
    public static IconImage Merge(DaxPicture body, DaxPicture? head, IReadOnlyList<byte>? colors)
    {
        ArgumentNullException.ThrowIfNull(body);
        var pixels = body.Frames[0].ToArray();
        if (head is not null)
        {
            var overlay = head.Frames[0];
            for (var index = 0; index < pixels.Length && index < overlay.Length; index++)
            {
                pixels[index] |= overlay[index];
            }
        }
        return new IconImage(body.PixelWidth, body.Height, Recolor(pixels, colors));
    }

    /// <summary>
    /// Color 0 made transparent and color 8 black; the six icon colors are repainted after that, on the colors it left
    /// (DKK saveload.pas:263-272).
    /// </summary>
    private static byte[] Recolor(byte[] pixels, IReadOnlyList<byte>? colors)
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
        KeyNotFoundException or InvalidDataException or IndexOutOfRangeException or FileNotFoundException or EndOfStreamException
            or FormatException or OverflowException;
}
