using System.Buffers.Binary;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Formats.Items;

namespace ChampionsOfKrynn.Formats.Tests;

public sealed class DaxItemBlockCodecTests
{
    [Fact]
    public void ReadsBoundedItemRecordsWithStableIds()
    {
        var mapper = new ItemRecordMapper();
        var codec = new ItemCollectionCodec();
        var first = Item(1, "Stale sword");
        var second = Item(2, "Stale shield");
        second.Equipped = true;
        var dax = CreateDax(
            7,
            codec.Write(
            [
                mapper.ToRecord(first),
                mapper.ToRecord(second),
            ]));

        var result = new DaxItemBlockCodec().Read(
            dax,
            7,
            firstItemId: 500);

        Assert.Equal(
            [500, 501],
            result.Select(item => item.Id.Value));
        Assert.Equal(
            ["1 Long Sword", "1 Long Sword"],
            result.Select(item => item.Name));
        Assert.True(result[1].Equipped);
    }

    [Fact]
    public void RejectsTruncatedItemRecord()
    {
        var dax = CreateDax(7, new byte[62]);

        Assert.Throws<EndOfStreamException>(
            () => new DaxItemBlockCodec().Read(
                dax,
                7,
                firstItemId: 1));
    }

    private static Item Item(int id, string name) =>
        new(
            new(id),
            name,
            new(1),
            new StandardItemData(0, new(0), 0),
            firstNameId: 18)
        {
            Weight = 2,
            Quantity = 1,
            Value = 10,
        };

    private static byte[] CreateDax(
        byte id,
        byte[] decoded)
    {
        using var stored = new MemoryStream();
        for (var offset = 0; offset < decoded.Length;)
        {
            var length = Math.Min(
                127,
                decoded.Length - offset);
            stored.WriteByte((byte)(length - 1));
            stored.Write(
                decoded,
                offset,
                length);
            offset += length;
        }
        var compressed = stored.ToArray();
        var data = new byte[
            2 + 9 + compressed.Length];
        BinaryPrimitives.WriteUInt16LittleEndian(
            data.AsSpan(0, 2),
            9);
        data[2] = id;
        BinaryPrimitives.WriteUInt32LittleEndian(
            data.AsSpan(3),
            0);
        BinaryPrimitives.WriteUInt16LittleEndian(
            data.AsSpan(7),
            checked((ushort)decoded.Length));
        BinaryPrimitives.WriteUInt16LittleEndian(
            data.AsSpan(9),
            checked((ushort)compressed.Length));
        compressed.CopyTo(data, 11);
        return data;
    }
}
