namespace ChampionsOfKrynn.Core.Tests;

using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;

public sealed class DomainModelTests
{
    [Fact]
    public void CharacterOwnsInventoryItemsById()
    {
        var character = CreateCharacter();
        var item = new Item(new(7), "Synthetic sword", KnownItemTypes.Hoopak, new StandardItemData(0, new(0), 0));

        character.AddItem(item);

        Assert.Same(item, character.Inventory.Single());
        Assert.Throws<InvalidOperationException>(() => character.AddItem(item));
    }

    [Fact]
    public void SpellbookUsesOriginalSlotCounts()
    {
        var spellbook = new SpellbookState();
        spellbook.SetMemorized(57, new(12), pending: true);
        spellbook.SetKnown(new(107), true);

        Assert.Equal(new MemorizedSpell(new(12), true), spellbook.Memorized[57]);
        Assert.True(spellbook.Known[106]);
    }

    [Fact]
    public void SpellbookRejectsInvalidIndexes()
    {
        var spellbook = new SpellbookState();

        Assert.Throws<ArgumentOutOfRangeException>(() => spellbook.SetMemorized(58, new(1)));
        Assert.Throws<ArgumentException>(() => spellbook.SetMemorized(0, null, pending: true));
        Assert.Throws<ArgumentOutOfRangeException>(() => spellbook.SetKnown(new(0), true));
        Assert.Throws<ArgumentOutOfRangeException>(() => spellbook.SetKnown(new(108), true));
    }

    [Fact]
    public void CharacterNameKeepsPascalLimit()
    {
        Assert.Throws<ArgumentException>(() =>
            new CharacterIdentity(new(1), "sixteen-characters", Race.Human, CharacterClass.Fighter, 0, 0));
    }

    [Fact]
    public void MoneyUsesOriginalSevenCoinSlots()
    {
        var money = new Money(1, 2, 3, 4, 5, 6, 7);

        Assert.Equal(5, money[CoinType.Steel]);
        Assert.Throws<ArgumentOutOfRangeException>(() => money[(CoinType)7]);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(54)]
    [InlineData(128)]
    public void ItemTypeIdAcceptsValidBaseItemIndexes(byte value)
    {
        var itemType = new ItemTypeId(value);

        Assert.Equal(value, itemType.Value);
    }

    [Fact]
    public void ItemTypeIdRejectsValuesOutsideBaseItemTable()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ItemTypeId(129));
    }

    private static Character CreateCharacter()
    {
        var identity = new CharacterIdentity(
            new(1),
            "Test character",
            Race.Human,
            CharacterClass.Fighter,
            0,
            0);

        return new(identity, new AbilityScores(), new SpellbookState());
    }
}
