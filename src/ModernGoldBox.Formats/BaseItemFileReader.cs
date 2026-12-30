using ModernGoldBox.Core.Items;

namespace ModernGoldBox.Formats;

/// <summary>
/// Reads the ITEMS file of Death Knights of Krynn (gameinit.pas:232-234) and Pool of Radiance (OVL11.PAS:155-159):
/// two bytes the source skips, then the 16-byte records of <see cref="BaseItem"/>.
/// </summary>
public sealed class BaseItemFileReader
{
    public const int HeaderLength = 2;

    /// <summary>The shipped file holds 128 records; the source's array has room for 129.</summary>
    public const int ShippedCount = 128;

    /// <exception cref="InvalidDataException">The file is not a whole number of records after its header.</exception>
    // The source reads SizeOf(baseItems) = 2064 bytes with BlockRead and does not check how many came back
    // (gameinit.pas:233), so the shipped 2050-byte file fills 128 records and leaves the 129th as it was, which is zero.
    public BaseItemTable Read(ReadOnlySpan<byte> data)
    {
        var body = data.Length - HeaderLength;
        if (body < 0 || body % BaseItem.Length != 0 || body / BaseItem.Length > BaseItemTable.Count)
        {
            throw new InvalidDataException(
                $"The ITEMS file must be {HeaderLength} bytes and up to {BaseItemTable.Count} records of {BaseItem.Length}; found {data.Length} bytes.");
        }

        var items = new BaseItem[body / BaseItem.Length];
        for (var index = 0; index < items.Length; index++)
        {
            var record = data.Slice(HeaderLength + index * BaseItem.Length, BaseItem.Length);
            items[index] = new BaseItem(
                record[0], record[1], record[2], record[3], record[4], record[5], record[6], record[7],
                record[8], record[9], record[10], record[11], record[12], record[13], record[14], record[15]);
        }

        return new BaseItemTable(items);
    }
}
