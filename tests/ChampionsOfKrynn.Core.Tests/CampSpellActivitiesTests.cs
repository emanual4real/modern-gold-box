using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CampSpellActivitiesTests
{
    [Fact]
    public void ResetMemorizeClearsOnlyPendingSlots()
    {
        var character = CreateCharacter();
        character.Spells.SetMemorized(0, new(1), true);
        character.Spells.SetMemorized(1, new(2));
        character.Spells.SpellPreparation = 4;

        CampSpellActivities.ResetMemorize(character);

        Assert.Null(character.Spells.Memorized[0]);
        Assert.Equal(new SpellId(2), character.Spells.Memorized[1]!.Spell);
        Assert.Equal(0, character.Spells.SpellPreparation);
    }

    [Fact]
    public void ResetScribeClearsPendingFlagsOnScrollItems()
    {
        var character = CreateCharacter();
        character.AddItem(new(
            new(1),
            "Scroll",
            new(40),
            new ScrollData(new(new(1), true), new(new(2), false), new(new(3), true))));

        CampSpellActivities.ResetScribe(character);

        var scroll = Assert.IsType<ScrollData>(character.Inventory[0].Variant);
        Assert.False(scroll.First.Pending);
        Assert.False(scroll.Second.Pending);
        Assert.False(scroll.Third.Pending);
    }

    [Fact]
    public void ResetPartyHandlesEveryCharacter()
    {
        var first = CreateCharacter();
        var second = CreateCharacter();
        first.Spells.SetMemorized(0, new(1), true);
        second.Spells.SetMemorized(0, new(2), true);

        CampSpellActivities.ResetParty([first, second]);

        Assert.Null(first.Spells.Memorized[0]);
        Assert.Null(second.Spells.Memorized[0]);
    }

    [Fact]
    public void NormalItemsAreNotTreatedAsScrolls()
    {
        var character = CreateCharacter();
        character.AddItem(new(
            new(1),
            "Item",
            new(1),
            new StandardItemData(1, new(2), 0x80)));

        CampSpellActivities.ResetScribe(character);

        Assert.IsType<StandardItemData>(character.Inventory[0].Variant);
    }

    private static Character CreateCharacter()
    {
        var identity = new CharacterIdentity(new(1), "Test character", Race.Human, CharacterClass.Cleric, 0, 0);
        return new(identity, new(), new());
    }
}
