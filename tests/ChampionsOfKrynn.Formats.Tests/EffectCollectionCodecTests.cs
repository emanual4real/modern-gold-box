using ChampionsOfKrynn.Formats.Magic;

namespace ChampionsOfKrynn.Formats.Tests;

public sealed class EffectCollectionCodecTests
{
    [Fact]
    public void EffectCollectionRoundTripsSyntheticRecords()
    {
        var bytes = new byte[EffectRecordCodec.SerializedLength * 2];
        bytes[0] = 15;
        bytes[1] = 0x34;
        bytes[2] = 0x12;
        bytes[3] = 7;
        bytes[4] = 1;
        bytes[5] = 9;
        bytes[6] = 8;
        bytes[7] = 7;
        bytes[8] = 6;
        bytes[9] = 68;
        var codec = new EffectCollectionCodec();

        var records = codec.Read(bytes);

        Assert.Equal(2, records.Count);
        Assert.Equal(15, records[0].Id.ChampionsNumber);
        Assert.Equal(bytes, codec.Write(records));
    }

    [Fact]
    public void CollectionRejectsPartialEffectRecord()
    {
        Assert.Throws<EndOfStreamException>(() => new EffectCollectionCodec().Read(new byte[8]));
    }
}
