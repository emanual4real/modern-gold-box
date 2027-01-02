using ModernGoldBox.Formats;
using ModernGoldBox.Presentation;

namespace ModernGoldBox.Presentation.Tests;

// DKK saveload.pas:LoadCharIconAnim (241-281) and PoR OVL17.PAS:150-235 on pictures of one row.
public sealed class HeadAndBodyIconArtTests
{
    [Theory]
    [InlineData(1, false, 5)]
    [InlineData(1, true, 133)]
    [InlineData(2, false, 69)]
    [InlineData(2, true, 197)]
    public void APictureEntryAddsTheSizeAndThePose(byte size, bool action, byte expected)
    {
        // saveload.pas:LoadCharIconAnim: +64 for the large icon, +128 for the action pose.
        Assert.Equal(expected, HeadAndBodyIconArt.PictureEntry(5, size, action));
    }

    [Fact]
    public void TheHeadAndBodyAreMergedAndRecolored()
    {
        // Entries 1 (ready) and 129 (action) of the small size: the head fills the first pixels, the body the rest.
        var heads = Archive((1, Picture(0x10, 0x80)), (129, Picture(0x20, 0x00)));
        var bodies = Archive((1, Picture(0x02, 0x09)), (129, Picture(0x00, 0x07)));
        var art = HeadAndBodyIconArt.FromArchives(name => name == "CHEAD.DAX" ? heads : bodies, 25);

        var poses = art.LoadIcon(1, 1, 1, [0xBA, 0, 0, 0, 0, 0])!;

        // 1 becomes 10, 9 (its second) 11, 8 black; 2 and 7 take their colors' 0; 0 stays clear.
        Assert.Equal([10, 0, 0, 11], poses[0].Pixels.Take(4));
        Assert.Equal([0, IconImage.Transparent, IconImage.Transparent, 0], poses[1].Pixels.Take(4));
    }

    // PoR keeps color 8 for its combat screen, whose palette shows it black (OVL31.PAS:90-100; OVL17.PAS:194-231 remaps
    // only the six icon colors); its icon editor shows that exchange (OVL16.PAS:1747).
    [Theory]
    [InlineData(IconBlacks.FromDarkGray, 0, 0, 8)]
    [InlineData(IconBlacks.AsStored, 8, 0, 8)]
    [InlineData(IconBlacks.Exchanged, 0, 8, 0)]
    public void TheBlacksOfAnIconFollowTheScreen(IconBlacks blacks, byte outline, byte chosenBlack, byte chosenDarkGray)
    {
        var body = new DaxPicture(1, 1, 0, 0, [[8, 1, 2, 0, 0, 0, 0, 0]]);

        var icon = HeadAndBodyIconArt.Merge(body, null, [0x00, 0x08, 0, 0, 0, 0], blacks);

        Assert.Equal([outline, chosenBlack, chosenDarkGray, IconImage.Transparent], icon.Pixels.Take(4));
    }

    // A head is shorter than its body, and only its own rows are merged.
    [Fact]
    public void AShortHeadCoversTheTopOfTheBody()
    {
        var body = new DaxPicture(2, 1, 0, 0, [[1, 0, 0, 0, 0, 0, 0, 0, 1, 1, 1, 1, 1, 1, 1, 1]]);
        var head = new DaxPicture(1, 1, 0, 0, [[0, 2, 0, 0, 0, 0, 0, 0]]);

        var icon = HeadAndBodyIconArt.Merge(body, head, null);

        Assert.Equal([1, 2, IconImage.Transparent], icon.Pixels.Take(3));
        Assert.All(icon.Pixels.Skip(8), color => Assert.Equal(1, color));
    }

    [Fact]
    public void APictureTheDataDoesNotHoldIsNoIcon()
    {
        var art = HeadAndBodyIconArt.FromArchives(_ => Archive((1, Picture(0, 0))), 25);

        Assert.Null(art.LoadIcon(5, 5, 1, [0, 0, 0, 0, 0, 0]));
        Assert.Null(art.LoadBacking());
    }

    // One row of eight pixels, the first four from the two bytes.
    private static byte[] Picture(byte first, byte second)
    {
        var data = new List<byte> { 1, 0, 1, 0, 0, 0, 0, 0, 1 };
        data.AddRange(new byte[8]);
        data.AddRange([first, second, 0, 0]);
        return [.. data];
    }

    private static byte[] Archive(params (int Id, byte[] Data)[] entries)
    {
        var payloads = entries.Select(entry => entry.Data.Chunk(127)
            .SelectMany(chunk => chunk.Prepend((byte)(chunk.Length - 1))).ToArray()).ToArray();
        using var archive = new MemoryStream();
        using var writer = new BinaryWriter(archive);
        writer.Write((ushort)(entries.Length * DaxArchiveCodec.EntrySize));
        var position = 0u;
        for (var index = 0; index < entries.Length; index++)
        {
            writer.Write((byte)entries[index].Id);
            writer.Write(position);
            writer.Write((ushort)entries[index].Data.Length);
            writer.Write((ushort)payloads[index].Length);
            position += (uint)payloads[index].Length;
        }
        foreach (var payload in payloads)
        {
            writer.Write(payload);
        }
        writer.Flush();
        return archive.ToArray();
    }
}
