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

    // DKK camp.pas:71, both games: a member out of action adds no rest time for spells waiting to be memorized.
    [Theory]
    [InlineData(true, 255)]
    [InlineData(false, 0)]
    public void ADownedMemberAddsNoMemorizingTime(bool inPlay, int minutes)
    {
        var character = CreateCharacter();
        character.Spells.SetMemorized(0, new(SpellKind.BlessCleric), true);
        character.InPlay = inPlay;

        Assert.Equal(minutes, new CampSpellPreparation(KnownSpellDefinitions.All).CalculateTotalMinutes(character));
    }

    private static Character CreateCharacter()
    {
        var identity = new CharacterIdentity(new(1), "Test character", Race.Human, CharacterClass.Cleric, 0, 0);
        return new(identity, new(), new());
    }
}
