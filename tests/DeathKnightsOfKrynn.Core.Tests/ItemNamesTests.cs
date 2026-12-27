using ModernGoldBox.Core.Items;
using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Items;

namespace DeathKnightsOfKrynn.Core.Tests;

public sealed class ItemNamesTests
{
    private static Item Thing(byte type, byte[] ids, byte quantity = 0, byte unidentified = 0) => new(
        "", type, ids, 0, 0, false, unidentified, false, 0, quantity, 0, 0, 0, 0, null);

    // charhlp.pas:489-519 with gdconsts.pas itemNameParts[8] = 'Mace': the word, and a space after it.
    [Fact]
    public void ASingleWordEndsInASpace() => Assert.Equal("Mace ", ItemNames.Build(Thing(1, [0, 0, 8]), false, false));

    // charhlp.pas:471-476: the inventory list starts with the equipped column.
    [Fact]
    public void TheInventoryListStartsWithTheEquippedColumn()
    {
        Assert.Equal(" No  Mace ", ItemNames.Build(Thing(1, [0, 0, 8]), true, false));
        Assert.Equal(" Yes Mace ", ItemNames.Build(Thing(1, [0, 0, 8]).With(_w => { _w.Equipped = true; }), true, false));
    }

    // charhlp.pas:484-487: with Detect Magic a plus, a save bonus or a curse is starred.
    [Fact]
    public void DetectMagicStarsMagicalItems()
    {
        Assert.Equal("* Mace ", ItemNames.Build(Thing(1, [0, 0, 8]).With(_w => { _w.Plus = 1; }), false, true));
        Assert.Equal("Mace ", ItemNames.Build(Thing(1, [0, 0, 8]), false, true));
    }

    // charhlp.pas:488-490 and 501-506: a quantity leads, and the only word takes the plural.
    [Fact]
    public void AQuantityPluralizesTheOnlyWord() => Assert.Equal("3 Maces ", ItemNames.Build(Thing(1, [0, 0, 8], 3), false, false));

    // charhlp.pas:491-495: a word whose bit in the unidentified mask is set is left out (part 3 is bit 0).
    [Fact]
    public void UnidentifiedWordsAreLeftOut() => Assert.Equal("", ItemNames.Build(Thing(1, [0, 0, 8], 0, 1), false, false));

    // charhlp.pas:497-500: the words come from the last to the first, '+1' (id 107) after 'Mace' is read "Mace +1".
    [Fact]
    public void TheWordsRunFromTheThirdToTheFirst() =>
        Assert.Equal("Mace +1 ", ItemNames.Build(Thing(1, [111, 0, 8]), false, false));
}
