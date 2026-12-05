using ChampionsOfKrynn.Formats.Items;
using ChampionsOfKrynn.Core.Items;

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
    public void ReadsObserved128RowTableWithoutInventingRow128()
    {
        // gameinit.pas:222-225 requests 129 rows; an observed ITEMS file has 128 complete rows.
        var data = new byte[BaseItemRecordCodec.ObservedFileLength];
        var records = new BaseItemRecordCodec().ReadItemsFile(data);
        var catalog = BaseItemCatalogBuilder.Build(records);

        Assert.Equal(128, records.Count);
        Assert.NotNull(catalog.Require(new ItemTypeId(127)));
        Assert.Throws<InvalidOperationException>(() => catalog.Require(new ItemTypeId(128)));
    }

    [Theory]
    [InlineData(BaseItemRecordCodec.ObservedFileLength - 1)]
    [InlineData(BaseItemRecordCodec.ObservedFileLength + 1)]
    [InlineData(BaseItemRecordCodec.FileLength + 1)]
    public void RejectsUnsupportedItemsFileLengths(int length)
    {
        Assert.Throws<InvalidDataException>(() => new BaseItemRecordCodec().ReadItemsFile(new byte[length]));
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

    [Fact]
    public void CatalogReaderComposesBoundedFileCodecAndDomainCatalog()
    {
        var data = new byte[BaseItemRecordCodec.FileLength];
        var codec = new BaseItemRecordCodec();
        var definition = new BaseItemRecordDto(
            1,
            1,
            2,
            6,
            0,
            2,
            0,
            0,
            0,
            1,
            8,
            1,
            3,
            0xff,
            0x14,
            0);
        codec.Write(definition).CopyTo(
            data,
            BaseItemRecordCodec.HeaderLength +
            42 * BaseItemRecordCodec.SerializedLength);

        var catalog = new BaseItemCatalogReader().Read(data);

        var loaded = catalog.Require(new ItemTypeId(42));
        Assert.Equal(1, loaded.Hands);
        Assert.Equal(3, loaded.Range);
        Assert.Equal(0x14, loaded.Properties);
    }

    [Fact]
    public void CatalogReaderLoadsAUserSuppliedPathReadOnly()
    {
        var path = Path.Combine(
            Path.GetTempPath(),
            $"items-{Guid.NewGuid():N}");
        File.WriteAllBytes(
            path,
            new byte[BaseItemRecordCodec.ObservedFileLength]);
        try
        {
            var catalog = new BaseItemCatalogReader().Read(path);

            Assert.NotNull(catalog.Require(new ItemTypeId(0)));
            Assert.True(File.Exists(path));
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }
}
