using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class SpellMenuListBuilderTests
{
    [Fact]
    public void MemorizedModeFiltersPendingAndUncastableByCastClass()
    {
        var character = CreateCharacter();
        character.Abilities[Ability.Wisdom] = new(9, 9);
        character.Progression.SetClassLevel(0, 1);
        character.Spells.SetMemorized(0, new(1));
        character.Spells.SetMemorized(1, new(9), pending: true);
        character.Spells.SetMemorized(2, new(15));

        var selection = new SpellMenuListBuilder()
            .Build(character, SpellMenuMode.Memorized);

        Assert.Equal([1], selection.Spells.Select(spell => spell.Value));
    }

    [Fact]
    public void PendingMemorizationModeMasksPreparationState()
    {
        var character = CreateCharacter();
        character.Abilities[Ability.Wisdom] = new(9, 9);
        character.Progression.SetClassLevel(0, 1);
        character.Spells.SetMemorized(0, new(1), pending: true);
        character.Spells.SetMemorized(1, new(2));

        var selection = new SpellMenuListBuilder()
            .Build(character, SpellMenuMode.PendingMemorization);

        Assert.Equal([1], selection.Spells.Select(spell => spell.Value));
    }

    [Fact]
    public void KnownNotMemorizedModeUsesSourceSpellKnownSemantics()
    {
        var character = CreateCharacter();
        character.Abilities[Ability.Wisdom] = new(9, 9);
        character.Progression.SetClassLevel(0, 1);
        character.Spells.SetKnown(new(1), true);
        character.Spells.SetKnown(new(101), true);
        character.Spells.SetKnown(new(102), true);
        character.Spells.SetMemorized(0, new(1));
        character.Spells.SetMemorized(1, new(101), pending: true);

        var selection = new SpellMenuListBuilder()
            .Build(character, SpellMenuMode.KnownNotMemorized);

        Assert.Contains(new(1), selection.Spells);
        Assert.DoesNotContain(new(101), selection.Spells);
        Assert.Contains(new(102), selection.Spells);
    }

    [Fact]
    public void CurrentAndAllScrollModesPreserveDistinctSpellIds()
    {
        var character = CreateCharacter();
        var first = new Item(
            new(1),
            "Scroll",
            new(39),
            new ScrollData(
                new(new(15), false),
                new(new(15), false),
                new(new(21), true)));
        var second = new Item(
            new(2),
            "Scroll",
            new(40),
            new ScrollData(
                new(new(21), false),
                new(new(31), false),
                new(new(0), false)));
        character.AddItem(first);
        character.AddItem(second);

        var current = new SpellMenuListBuilder()
            .Build(character, SpellMenuMode.CurrentScroll);
        var all = new SpellMenuListBuilder()
            .Build(character, SpellMenuMode.AllScrolls);

        Assert.Equal([15, 21], current.Spells.Select(spell => spell.Value));
        Assert.Equal([15, 21, 31], all.Spells.Select(spell => spell.Value));
    }

    [Fact]
    public void PendingScribingModeIncludesOnlyPendingScrollEntries()
    {
        var character = CreateCharacter();
        character.AddItem(new(
            new(1),
            "Scroll",
            new(39),
            new ScrollData(
                new(new(15), false),
                new(new(21), true),
                new(new(31), true))));

        var selection = new SpellMenuListBuilder()
            .Build(character, SpellMenuMode.PendingScribing);

        Assert.Equal([21, 31], selection.Spells.Select(spell => spell.Value));
    }

    [Fact]
    public void LearnModeUsesRobeSlotTableAndKnownFilter()
    {
        var character = CreateCharacter();
        character = new(
            new(
                character.Identity.Id,
                character.Identity.Name,
                character.Identity.Race,
                character.Identity.CharacterClass,
                character.Identity.Gender,
                character.Identity.Alignment)
            {
                RobeOrder = 1,
            },
            character.Abilities,
            character.Spells);
        character.SpellSlots.Set(3, 1, 1);
        character.Spells.SetKnown(new(15), true);

        var selection = new SpellMenuListBuilder()
            .Build(character, SpellMenuMode.Learn);

        Assert.DoesNotContain(new(15), selection.Spells);
        Assert.Contains(new(10), selection.Spells);
    }

    [Theory]
    [InlineData(SpellMenuMode.Memorized)]
    [InlineData(SpellMenuMode.KnownNotMemorized)]
    [InlineData(SpellMenuMode.CurrentScroll)]
    [InlineData(SpellMenuMode.AllScrolls)]
    [InlineData(SpellMenuMode.PendingMemorization)]
    [InlineData(SpellMenuMode.PendingScribing)]
    public void EveryMenuModeReturnsASelectionForAnEmptyCharacter(
        SpellMenuMode mode)
    {
        var selection = new SpellMenuListBuilder()
            .Build(CreateCharacter(), mode);

        Assert.NotNull(selection);
        Assert.Empty(selection.Spells);
    }

    [Fact]
    public void SelectionServiceRejectsOutOfRangeAndUnknownIds()
    {
        var selection = new SpellMenuSelection(
            [new(1), new(2)],
            [1]);
        var service = new SpellSelectionService();

        Assert.Equal(new(2), service.Select(selection, 1));
        Assert.Null(service.SelectById(selection, new(3)));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => service.Select(selection, 2));
    }

    private static Character CreateCharacter() =>
        new(
            new(
                new(1),
                "Caster",
                Race.Human,
                CharacterClass.Cleric,
                0,
                0),
            new(),
            new());
}
