using System.Buffers.Binary;
using System.Text;
using ModernGoldBox.Core.Items;

namespace ModernGoldBox.Formats;

/// <summary>
/// The 63-byte item record that Death Knights of Krynn (types.pas, lines 88-106) and Pool of Radiance (POOLVARS.PAS:105-127)
/// write as it lies in memory: a String[40] name, a flag and a link the port skips, then the values from offset 46.
/// </summary>
public static class ItemRecord
{
    public const int Length = 63;

    /// <summary>The bytes before the item type: the name, its flag and the link to the next item.</summary>
    public const int ValuesOffset = 46;

    private const int NameCapacity = 40;

    /// <param name="scroll">Whether an item type is a scroll, whose last three bytes are its spells; each game numbers them.</param>
    public static Item Read(ReadOnlySpan<byte> record, Func<byte, bool> scroll)
    {
        if (record.Length < Length)
        {
            throw new InvalidDataException($"An item record takes {Length} bytes; found {record.Length}.");
        }

        var type = record[46];
        var isScroll = scroll(type);
        return new Item(
            Encoding.Latin1.GetString(record.Slice(1, Math.Min((int)record[0], NameCapacity))),
            type,
            record.Slice(47, 3).ToArray(),
            (sbyte)record[50],
            (sbyte)record[51],
            record[52] != 0,
            record[53],
            record[54] != 0,
            BinaryPrimitives.ReadUInt16LittleEndian(record[55..]),
            record[57],
            BinaryPrimitives.ReadUInt16LittleEndian(record[58..]),
            record[60],
            record[61],
            record[62],
            isScroll ? [new ScrollSpell((byte)(record[60] & 0x7F), record[60] > 0x7F),
                new ScrollSpell((byte)(record[61] & 0x7F), record[61] > 0x7F),
                new ScrollSpell((byte)(record[62] & 0x7F), record[62] > 0x7F)] : null);
    }
}
