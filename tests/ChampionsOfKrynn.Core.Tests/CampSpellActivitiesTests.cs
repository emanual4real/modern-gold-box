using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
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
        character.Spells.SetMemorized(0, new(SpellKind.BlessCleric), true);
        character.Spells.SetMemorized(1, new(SpellKind.Curse));
        character.Spells.SpellPreparation = 4;

        CampSpellActivities.ResetMemorize(character);

        Assert.Null(character.Spells.Memorized[0]);
        Assert.Equal(new SpellId(SpellKind.Curse), character.Spells.Memorized[1]!.Spell);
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
            new ScrollData(new(new(SpellKind.BlessCleric), true), new(new(SpellKind.Curse), false), new(new(SpellKind.CureLightWounds), true))));

        CampSpellActivities.ResetScribe(character);

        var scroll = Assert.IsType<ScrollData>(character.Inventory[0].Variant);
        Assert.False(scroll.First.Pending);
        Assert.False(scroll.Second.Pending);
        Assert.False(scroll.Third.Pending);
    }

    [Fact]
    public void ResetPartyKeepsEveryCharactersPendingSpells()
    {
        var first = CreateCharacter();
        var second = CreateCharacter();
        first.Spells.SetMemorized(0, new(SpellKind.BlessCleric), true);
        second.Spells.SetMemorized(0, new(SpellKind.Curse), true);

        CampSpellActivities.ResetParty([first, second]);

        Assert.True(first.Spells.Memorized[0]!.Pending);
        Assert.True(second.Spells.Memorized[0]!.Pending);
    }

    [Fact]
    public void NormalItemsAreNotTreatedAsScrolls()
    {
        var character = CreateCharacter();
        character.AddItem(new(
            new(1),
            "Item",
            new(1),
            new StandardItemData(1, 2, 0x80)));

        CampSpellActivities.ResetScribe(character);

        Assert.IsType<StandardItemData>(character.Inventory[0].Variant);
    }

    [Fact]
    public void CompletePartyScribesBeforeMemorizingAndConsumesScroll()
    {
        var character = CreateCharacter();
        character.Spells.SetMemorized(0, new(SpellKind.CureLightWounds), pending: true);
        character.AddItem(new(
            new(1),
            "Scroll",
            new(40),
            new ScrollData(new(new(SpellKind.BlessCleric), true), new(new(0), false), new(new(0), false))));
        character.Spells.SpellPreparation = 4;

        var completed = CampSpellActivities.CompleteParty([character]);

        Assert.Equal(
            [new SpellId(SpellKind.BlessCleric), new SpellId(SpellKind.CureLightWounds)],
            completed.Select(result => result.Spell));
        Assert.True(completed[0].Scribed);
        Assert.True(character.Spells.Known[0]);
        Assert.Empty(character.Inventory);
        Assert.False(character.Spells.Memorized[0]!.Pending);
        Assert.Equal(0, character.Spells.SpellPreparation);
    }

    [Fact]
    public void CompletePartyPreservesUnfinishedScrollEntries()
    {
        var character = CreateCharacter();
        character.AddItem(new(
            new(1),
            "Scroll",
            new(40),
            new ScrollData(new(new(SpellKind.BlessCleric), true), new(new(SpellKind.Curse), false), new(new(0), false))));

        CampSpellActivities.CompleteParty([character]);

        var scroll = Assert.IsType<ScrollData>(Assert.Single(character.Inventory).Variant);
        Assert.Equal(new SpellId(0), scroll.First.Spell);
        Assert.Equal(new SpellId(SpellKind.Curse), scroll.Second.Spell);
    }

    [Fact]
    public void CompletePartyLeavesExistingReadyMemorizationUntouched()
    {
        var character = CreateCharacter();
        character.Spells.SetMemorized(0, new(SpellKind.CureLightWounds));

        var completed = CampSpellActivities.CompleteParty([character]);

        Assert.Empty(completed);
        Assert.False(character.Spells.Memorized[0]!.Pending);
    }

    private static Character CreateCharacter()
    {
        var identity = new CharacterIdentity(new(1), "Test character", Race.Human, CharacterClass.Cleric, 0, 0);
        return new(identity, new(), new());
    }
}
