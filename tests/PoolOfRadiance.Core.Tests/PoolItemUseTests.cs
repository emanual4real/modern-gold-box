using ModernGoldBox.Core.Items;
using PoolOfRadiance.Core.Characters;
using PoolOfRadiance.Core.Items;

namespace PoolOfRadiance.Core.Tests;

public sealed class PoolItemUseTests
{
    private static Item Charged(byte effect, byte charges, byte quantity = 0, byte special = 0) =>
        new("item", 1, [0, 0, 0], 0, 0, false, 0, false, 1, quantity, 0, charges, effect, special, null);

    // OVL19.PAS: usable with a spell byte and a third byte below $80; a number past 56 is $17 more than the spell's.
    [Theory]
    [InlineData(3, 0, 3)]
    [InlineData(0, 0, 0)]
    [InlineData(3, 0x80, 0)]
    [InlineData(57, 0, 34)]
    public void AnItemCastsItsSpell(byte effect, byte special, byte spell) =>
        Assert.Equal(spell, PoolItemUse.Spell(Charged(effect, 1, special: special)));

    // OVL19.PAS:808-825: one of a stack first, then a charge, and the item goes with the last; no charges never run out.
    [Fact]
    public void UsingSpendsAStackedOneThenACharge()
    {
        var item = Charged(3, 2, quantity: 2);
        var member = new PoolCharacter();
        member.Items.Add(item);

        PoolItemUse.Spend(member, item, 3);
        Assert.Equal((1, 2), (item.Quantity, item.Charges));
        PoolItemUse.Spend(member, item, 3);
        Assert.Equal(1, item.Charges);
        PoolItemUse.Spend(member, item, 3);
        Assert.Empty(member.Items);

        var endless = Charged(3, 0);
        member.Items.Add(endless);
        PoolItemUse.Spend(member, endless, 3);
        Assert.Single(member.Items);
    }
}
