using ChampionsOfKrynn.Formats.Items;

namespace ChampionsOfKrynn.Formats.Tests;

public sealed class ItemCollectionCodecTests
{
    [Fact]
    public void EmptyItemCollectionRoundTrips()
    {
        var codec = new ItemCollectionCodec();

        Assert.Empty(codec.Read([]));
        Assert.Empty(codec.Write([]));
    }

    [Fact]
    public void CollectionRejectsPartialItemRecord()
    {
        Assert.Throws<EndOfStreamException>(() => new ItemCollectionCodec().Read(new byte[62]));
    }
}
