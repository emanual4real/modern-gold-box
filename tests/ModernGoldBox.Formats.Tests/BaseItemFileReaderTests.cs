using ModernGoldBox.Core.Items;
using ModernGoldBox.Formats;

namespace ModernGoldBox.Formats.Tests;

// Expectations come from types.pas (DKK) lines 255-278 (TBaseItem) and gameinit.pas lines 232-234 (reading ITEMS). Pool of
// Radiance's TItemRow (POOLVARS.PAS:555-575) and its read (OVL11.PAS:155-159) agree.
public sealed class BaseItemFileReaderTests
{
    private static byte[] File(int records, Func<int, byte[]>? record = null)
    {
        var data = new byte[BaseItemFileReader.HeaderLength + records * BaseItem.Length];
        for (var index = 0; index < records; index++)
        {
            (record?.Invoke(index) ?? new byte[BaseItem.Length]).CopyTo(data, BaseItemFileReader.HeaderLength + index * BaseItem.Length);
        }

        return data;
    }

    // types.pas:255-278: the fields come in this order, 16 bytes in all.
    [Fact]
    public void ARecordIsReadFieldByFieldInTheOrderOfTheDeclaration()
    {
        var table = new BaseItemFileReader().Read(File(1, _ => [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16]));

        Assert.Equal(new BaseItem(1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16), table[0]);
    }

    // gameinit.pas:233: the shipped file holds 128 records; the 129th stays zero.
    [Fact]
    public void TheShippedFileLeavesTheLastRecordZero()
    {
        var table = new BaseItemFileReader().Read(File(BaseItemFileReader.ShippedCount, i => [(byte)(i + 1), .. new byte[15]]));

        Assert.Equal(128, table[127].Slot);
        Assert.Equal(default, table[128]);
        Assert.Equal(2 + 128 * 16, 2050);
    }

    [Fact]
    public void AFullFileFillsTheWholeTable()
    {
        var table = new BaseItemFileReader().Read(File(BaseItemTable.Count, i => [(byte)i, .. new byte[15]]));

        Assert.Equal(128, table[128].Slot);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2 + 15)]
    [InlineData(2 + 130 * 16)]
    public void AFileThatIsNotWholeRecordsIsRefused(int length)
    {
        Assert.Throws<InvalidDataException>(() => new BaseItemFileReader().Read(new byte[length]));
    }

    // Line 267 and 273: the damage modifiers are Bytes; the source casts them to ShortInt where it adds them.
    [Theory]
    [InlineData(0, 0)]
    [InlineData(3, 3)]
    [InlineData(255, -1)]
    [InlineData(128, -128)]
    public void TheDamageModifierIsSignedWhereTheSourceCastsIt(int raw, int expected)
    {
        Assert.Equal(expected, new BaseItem(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, (byte)raw, 0, 0, 0, 0).SignedDamageModifier);
    }

    // gdvars.pas:334: the array is 0..128.
    [Fact]
    public void AKindPastTheTableIsAnError()
    {
        var table = new BaseItemTable([]);

        Assert.Equal(default, table[128]);
        Assert.Throws<ArgumentOutOfRangeException>(() => table[129]);
        Assert.Throws<ArgumentOutOfRangeException>(() => table[-1]);
    }
}
