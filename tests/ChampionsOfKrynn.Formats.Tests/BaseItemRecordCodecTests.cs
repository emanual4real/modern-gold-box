using ChampionsOfKrynn.Formats.Items;

namespace ChampionsOfKrynn.Formats.Tests;

public sealed class BaseItemRecordCodecTests
{
    [Fact]
    public void RoundTripsAllBaseItemFields()
    {
        var bytes = new byte[]
        {
            2, 1, 3, 6, 0xFE, 2, 4, 0x81,
            0x7F, 1, 8, 0xFC, 7, 0x28, 0x12, 0x34,
        };
        var codec = new BaseItemRecordCodec();

        var record = codec.Read(bytes);

        Assert.Equal(2, record.Slot);
        Assert.Equal(-2, record.LargeDamageModifier);
        Assert.Equal(-4, record.SmallDamageModifier);
        Assert.Equal(bytes, codec.Write(record));
    }

    [Fact]
    public void RejectsTruncatedRecord()
    {
        Assert.Throws<EndOfStreamException>(
            () => new BaseItemRecordCodec().Read(
                new byte[BaseItemRecordCodec.SerializedLength - 1]));
    }

    [Fact]
    public void ReadsExactItemsTableAfterTwoByteHeader()
    {
        var data = new byte[BaseItemRecordCodec.FileLength];
        data[0] = 0x34;
        data[1] = 0x12;
        var codec = new BaseItemRecordCodec();
        var definition = new BaseItemRecordDto(
            0, 0, 0, 0, 0, 0, 0, 0,
            0, 0, 0, 0, 0, 0, 0, 0);
        codec.Write(definition).CopyTo(
            data,
            BaseItemRecordCodec.HeaderLength);

        var records = codec.ReadItemsFile(data);

        Assert.Equal(
            BaseItemRecordCodec.ItemCount,
            records.Count);
        Assert.Equal(
            definition,
            records[0]);
    }

    [Fact]
    public void MapsDomainDefinitionWithoutOpaqueTail()
    {
        var codec = new BaseItemRecordMapper();
        var record = new BaseItemRecordDto(
            1, 2, 3, 4, 5, 6, 7, 8,
            9, 10, 11, 12, 13, 14, 15, 16);

        var definition = codec.ToDomain(record);
        var restored = codec.ToRecord(
            definition,
            record.PropertiesTail);

        Assert.Equal(record, restored);
        Assert.Equal(14, definition.ClassMask);
    }

    [Fact]
    public void BuildsClassMaskCatalogFromItemRows()
    {
        var records = Enumerable.Range(
                0,
                BaseItemRecordCodec.ItemCount)
            .Select(index => new BaseItemRecordDto(
                0, 0, 0, 0, 0, 0, 0, 0,
                0, 0, 0, 0, 0, (byte)(index & 0xFF),
                0, 0))
            .ToArray();

        var catalog = BaseItemCatalogBuilder.BuildClassMasks(
            records);

        Assert.Equal(0x2A, catalog.Require(new(42)));
    }
}
