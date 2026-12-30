using ModernGoldBox.Core.Items;
using ModernGoldBox.Formats;
using PoolOfRadiance.Formats.Items;

namespace PoolOfRadiance.Formats.Tests;

// Expectations come from OVL03.PAS:1327-1355 (the block is read record by record) and OVL22.PAS:2020-2025 (a scroll's slot).
public sealed class PoolItemBlockTests
{
    private static BaseItemTable Table(params byte[] slots) =>
        new([.. slots.Select(slot => new BaseItem(slot, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0))]);

    private static byte[] Block(params byte[] types)
    {
        var block = new byte[types.Length * ItemRecord.Length];
        for (var index = 0; index < types.Length; index++)
        {
            block[index * ItemRecord.Length + ItemRecord.ValuesOffset] = types[index];
        }
        return block;
    }

    [Fact]
    public void TheRecordsAreReadInTheOrderOfTheBlock() =>
        Assert.Equal([1, 0], PoolItemBlock.Read(Block(1, 0), Table(0, 0)).Select(item => (int)item.Type));

    [Theory]
    [InlineData(10, false)]
    [InlineData(11, true)]
    [InlineData(13, true)]
    [InlineData(14, false)]
    public void TheSlotOfTheBaseItemMakesAScroll(byte slot, bool scroll) =>
        Assert.Equal(scroll, PoolItemBlock.Read(Block(0), Table(slot))[0].ScrollSpells is not null);

    [Fact]
    public void APartRecordIsRefused() =>
        Assert.Throws<InvalidDataException>(() => PoolItemBlock.Read(new byte[ItemRecord.Length + 1], Table(0)));
}
