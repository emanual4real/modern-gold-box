using ChampionsOfKrynn.Formats.Presentation;
using ModernGoldBox.Formats;

namespace ChampionsOfKrynn.Formats.Tests;

public sealed class DaxAudioCatalogTests
{
    [Fact]
    public void ReadsDriverAndSoundPayloads()
    {
        var catalog = new DaxAudioCatalog(
            CreateArchive(2, [1, 2, 3]),
            CreateArchive(7, [4, 5]));

        Assert.Equal([1, 2, 3],
            catalog.ReadDriver(1));
        Assert.Equal([4, 5],
            catalog.ReadSound(7));
    }

    private static byte[] CreateArchive(
        byte entryId,
        byte[] decoded)
    {
        using var payload = new MemoryStream();
        payload.WriteByte(
            checked((byte)(decoded.Length - 1)));
        payload.Write(decoded);
        using var archive = new MemoryStream();
        using (var writer = new BinaryWriter(
                   archive,
                   System.Text.Encoding.UTF8,
                   leaveOpen: true))
        {
            writer.Write(
                (ushort)DaxArchiveCodec.EntrySize);
            writer.Write(entryId);
            writer.Write(0u);
            writer.Write(
                checked((ushort)decoded.Length));
            writer.Write(
                checked((ushort)payload.Length));
        }
        archive.Write(payload.ToArray());
        return archive.ToArray();
    }
}
