using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CampScribeCommandTests
{
    private readonly CampScribeCommand command = new([new(new(SpellKind.Curse), 2, 0)]);

    [Fact]
    public void MarksFirstMatchingScrollSpellPending()
    {
        var character = CreateCharacter();
        character.SpellSlots.Set(0, 2, 1);
        character.AddItem(CreateScroll());

        var result = command.Execute(character, new(SpellKind.Curse));

        Assert.True(result.Succeeded);
        var scroll = Assert.IsType<ScrollData>(character.Inventory[0].Variant);
        Assert.True(scroll.Second.Pending);
    }

    // DECIDED (user, 2026-12-23, Fix; CA-D9): camp.pas:575-586 marked a non-scroll whose overlaid byte matched; only the readable scroll is marked now.
    [Fact]
    public void LeavesANonScrollItemWhoseSpellSlotByteMatchesAlone()
    {
        var character = CreateCharacter();
        character.SpellSlots.Set(0, 2, 1);
        character.AddItem(new(
            new(2),
            "Wand",
            new(5),
            new StandardItemData(9, 0, 2)));
        character.AddItem(CreateScroll());

        var result = command.Execute(character, new(SpellKind.Curse));

        Assert.True(result.Succeeded);
        var data = Assert.IsType<StandardItemData>(character.Inventory[0].Variant);
        Assert.Equal(2, data.Special);
        Assert.True(Assert.IsType<ScrollData>(character.Inventory[1].Variant).Second.Pending);
    }

    [Fact]
    public void RejectsSpellAlreadyKnown()
    {
        var character = CreateCharacter();
        character.Spells.SetKnown(new(SpellKind.Curse), true);
        character.SpellSlots.Set(0, 2, 1);
        character.AddItem(CreateScroll());

        var result = command.Execute(character, new(SpellKind.Curse));

        Assert.False(result.Succeeded);
        Assert.Contains("already know", result.FailureReason);
    }

    [Fact]
    public void RejectsSpellAlreadyPending()
    {
        var character = CreateCharacter();
        character.SpellSlots.Set(0, 2, 1);
        character.AddItem(new(
            new(1),
            "Scroll",
            new(40),
            new ScrollData(new(new(SpellKind.BlessCleric), false), new(new(SpellKind.Curse), true), new(new(0), false))));

        var result = command.Execute(character, new(SpellKind.Curse));

        Assert.False(result.Succeeded);
        Assert.Contains("already scribing", result.FailureReason);
    }

    [Fact]
    public void RejectsMissingSlotAllowance()
    {
        var character = CreateCharacter();
        character.AddItem(CreateScroll());

        var result = command.Execute(character, new(SpellKind.Curse));

        Assert.False(result.Succeeded);
        Assert.Contains("can not scribe", result.FailureReason);
    }

    [Fact]
    public void MarksOnlyTheSelectedScrollSlot()
    {
        var character = CreateCharacter();
        character.SpellSlots.Set(0, 2, 1);
        var first = CreateScroll();
        var second = new Item(
            new(2),
            "Second scroll",
            new(40),
            new ScrollData(
                new(new(SpellKind.BlessCleric), false),
                new(new(SpellKind.Curse), false),
                new(new(0), false)));
        character.AddItem(first);
        character.AddItem(second);

        var result = command.Execute(character, new(SpellKind.Curse), second, 1);

        Assert.True(result.Succeeded);
        Assert.False(
            Assert.IsType<ScrollData>(first.Variant).Second.Pending);
        Assert.True(
            Assert.IsType<ScrollData>(second.Variant).Second.Pending);
    }

    private static Character CreateCharacter()
    {
        var identity = new CharacterIdentity(new(1), "Test character", Race.Human, CharacterClass.Cleric, 0, 0);
        return new(identity, new(), new());
    }

    private static Item CreateScroll() =>
        new(
            new(1),
            "Scroll",
            new(40),
            new ScrollData(new(new(SpellKind.BlessCleric), false), new(new(SpellKind.Curse), false), new(new(0), false)));
}
