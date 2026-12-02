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
    public void RemoveFirstMemorizedClearsOnlyFirstSlotWithoutSorting()
    {
        var spellbook = new SpellbookState();
        spellbook.SetMemorized(0, new(9));
        spellbook.SetMemorized(1, new(7), pending: true);
        spellbook.SetMemorized(2, new(7));
        spellbook.SetMemorized(3, new(3));

        var removed = spellbook.RemoveFirstMemorized(new(7));

        Assert.True(removed);
        Assert.Equal(9, spellbook.Memorized[0]!.Spell.Value);
        Assert.Null(spellbook.Memorized[1]);
        Assert.Equal(7, spellbook.Memorized[2]!.Spell.Value);
        Assert.Equal(3, spellbook.Memorized[3]!.Spell.Value);
    }

    [Fact]
    public void RemoveFirstMemorizedLeavesMissingSpellUnchanged()
    {
        var spellbook = new SpellbookState();
        spellbook.SetMemorized(0, new(9));

        Assert.False(spellbook.RemoveFirstMemorized(new(7)));
        Assert.Equal(9, spellbook.Memorized[0]!.Spell.Value);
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
    [InlineData(31)]
    [InlineData(51)]
    [InlineData(52)]
    [InlineData(53)]
    public void PascalHelplessEffectsDisableCharacter(byte effectId)
    {
        var character = CreateCharacter();
        character.AddEffect(new(new(effectId), 1, 0, 0));

        Assert.True(character.IsHelpless());
    }

    [Fact]
    public void OtherEffectsDoNotDisableCharacter()
    {
        var character = CreateCharacter();
        character.AddEffect(new(new(30), 1, 0, 0));

        Assert.False(character.IsHelpless());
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
