using ModernGoldBox.Formats;

namespace DeathKnightsOfKrynn.Audio;

/// <summary>MUSIC.DAX: the driver image in entry 0 (music.pas:LoadDriverCode) and a music block in each other entry (LoadMusicBank).</summary>
public sealed class DkkMusicFile(byte[] archive)
{
    public const string FileName = "MUSIC.DAX";

    private const byte DriverEntry = 0;

    private readonly DaxArchiveCodec codec = new();

    /// <summary>The driver image, or null when the file holds none.</summary>
    public byte[]? Driver => Bank(DriverEntry);

    /// <summary>The block of an entry, or null when the file has no such entry.</summary>
    public byte[]? Bank(byte id)
    {
        try
        {
            return codec.ReadEntry(archive, id, 0xFFFF).Data;
        }
        catch (KeyNotFoundException)
        {
            return null;
        }
    }
}
