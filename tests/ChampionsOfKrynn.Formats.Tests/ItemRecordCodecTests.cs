using ChampionsOfKrynn.Formats.Items;
using ChampionsOfKrynn.Core.Items;

namespace ChampionsOfKrynn.Formats.Tests;

public sealed class ItemRecordCodecTests
{
    private static readonly byte[] Sample = CreateSample();

    [Fact]
    public void ReadConsumesExactlyOneItemRecord()
    {
        var record = new ItemRecordCodec().Read(Sample);

        Assert.Equal("Synthetic item", record.Name.Value);
        Assert.Equal(1, record.InUse);
        Assert.Equal(67, record.ItemType.Value);
        Assert.Equal((sbyte)-3, record.Plus);
        Assert.Equal((ushort)1234, record.Weight);
        Assert.Equal(42, record.Quantity);
        Assert.Equal(new byte[] { 9, 8, 7, 6 }, record.NextPointer.ToArray());
        Assert.Equal(new byte[] { 4, 5, 6 }, record.NameIds.ToArray());
        Assert.Equal(new byte[] { 10, 20, 30 }, record.Variant.ToArray());
    }

    [Fact]
    public void RoundTripPreservesAllSyntheticBytes()
    {
        var codec = new ItemRecordCodec();

        var decoded = codec.Read(Sample);
        var encoded = codec.Write(decoded);

        Assert.Equal(Sample, encoded);
    }

    [Fact]
    public void ReadRejectsTruncatedRecord()
    {
        var codec = new ItemRecordCodec();

        var error = Assert.Throws<EndOfStreamException>(() => codec.Read(Sample.AsSpan(0, 62)));

        Assert.Contains("63 bytes", error.Message);
    }

    [Fact]
    public void ReadRejectsInvalidItemType()
    {
        var invalid = Sample.ToArray();
        invalid[46] = 129;

        Assert.Throws<ArgumentOutOfRangeException>(() => new ItemRecordCodec().Read(invalid));
    }

    [Fact]
    public void PascalStringRejectsLengthAboveForty()
    {
        var invalid = new byte[41];
        invalid[0] = 41;

        Assert.Throws<FormatException>(() => PascalString40.Parse(invalid));
    }

    [Fact]
    public void MapperCreatesStandardItemWithoutPersistingPointer()
    {
        var dto = new ItemRecordCodec().Read(Sample);

        var item = new ItemRecordMapper().ToDomain(dto, new(17));

        Assert.Equal(17, item.Id.Value);
        var standard = Assert.IsType<StandardItemData>(item.Variant);
        Assert.Equal(10, standard.Charges);
        Assert.Equal(20, standard.Effect);
        Assert.Equal(30, standard.Special);
    }

    [Fact]
    public void MapperPreservesPendingScrollSpellsAndOpaqueBytes()
    {
        var scrollBytes = Sample.ToArray();
        scrollBytes[46] = ItemRecordMapper.MageScrollItemType;
        scrollBytes[60] = 0x81;
        scrollBytes[61] = 0;
        scrollBytes[62] = 42;
        var codec = new ItemRecordCodec();
        var mapper = new ItemRecordMapper();
        var dto = codec.Read(scrollBytes);

        var item = mapper.ToDomain(dto, new(3));
        var scroll = Assert.IsType<ScrollData>(item.Variant);
        var remapped = mapper.ToRecord(item, dto);

        Assert.True(scroll.First.Pending);
        Assert.Equal(1, scroll.First.Spell.ChampionsNumber);
        Assert.Equal(scrollBytes, codec.Write(remapped));
    }

    private static byte[] CreateSample()
    {
        var bytes = new byte[ItemRecordCodec.SerializedLength];
        PascalString40.Create("Synthetic item").WriteTo(bytes.AsSpan(0, 41));
        bytes[41] = 1;
        new byte[] { 9, 8, 7, 6 }.CopyTo(bytes, 42);
        bytes[46] = 67;
        new byte[] { 4, 5, 6 }.CopyTo(bytes, 47);
        bytes[50] = unchecked((byte)-3);
        bytes[51] = 2;
        bytes[52] = 1;
        bytes[53] = 3;
        bytes[54] = 0;
        bytes[55] = 0xD2;
        bytes[56] = 0x04;
        bytes[57] = 42;
        bytes[58] = 0x34;
        bytes[59] = 0x12;
        new byte[] { 10, 20, 30 }.CopyTo(bytes, 60);
        return bytes;
    }
}
