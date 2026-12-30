using ModernGoldBox.Formats;

namespace ModernGoldBox.Formats.Tests;

// Expectations come from types.pas (DKK) lines 88-106 (TItem) and POOLVARS.PAS (PoR) lines 105-127 (TMenuLine).
public sealed class ItemRecordTests
{
    private static byte[] Record(byte type)
    {
        var record = new byte[ItemRecord.Length];
        record[0] = 4;
        "Mace"u8.CopyTo(record.AsSpan(1));
        byte[] values = [type, 1, 2, 3, 0xFF, 2, 1, 5, 1, 0x34, 0x12, 7, 0x78, 0x56, 0x81, 2, 3];
        values.CopyTo(record, ItemRecord.ValuesOffset);
        return record;
    }

    [Fact]
    public void TheValuesFollowTheNameAndTheLink()
    {
        var item = ItemRecord.Read(Record(10), _ => false);

        Assert.Equal("Mace", item.Name);
        Assert.Equal(10, item.Type);
        Assert.Equal([1, 2, 3], item.NameIds);
        Assert.Equal((-1, 2), (item.Plus, item.SaveBonus));
        Assert.True(item.Equipped);
        Assert.Equal(5, item.UnidentifiedMask);
        Assert.True(item.Cursed);
        Assert.Equal(0x1234, item.Weight);
        Assert.Equal(7, item.Quantity);
        Assert.Equal(0x5678, item.Value);
        Assert.Equal((0x81, 2, 3), (item.Charges, item.Effect, item.Special));
        Assert.Null(item.ScrollSpells);
    }

    // The last three bytes of a scroll are its spells; bit 7 marks one not yet learned or cast.
    [Fact]
    public void AScrollsLastThreeBytesAreItsSpells()
    {
        var item = ItemRecord.Read(Record(39), type => type == 39);

        Assert.Equal([(1, true), (2, false), (3, false)], item.ScrollSpells!.Select(spell => ((int)spell.Spell, spell.Pending)));
    }

    [Fact]
    public void AShortRecordIsRefused() =>
        Assert.Throws<InvalidDataException>(() => ItemRecord.Read(new byte[ItemRecord.Length - 1], _ => false));
}
