using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Presentation.Camp;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Presentation.Tests;

public sealed class CampScreenSessionTests
{
    [Fact]
    public void RestAndViewUseActiveCampState()
    {
        var first = CreateCharacter(1, "First");
        var second = CreateCharacter(2, "Second");
        var camp = new CampSession(new Party([first, second]));
        var screen = new CampScreenSession(
            camp,
            new FixedRandom());

        screen.MoveSelection(4);
        screen.Activate();
        Assert.Contains("Rested", screen.Status);

        screen.MoveSelection(-4);
        screen.Activate();
        Assert.Equal(CampScreenMode.View, screen.Mode);
        screen.SelectNext();
        Assert.Same(second, camp.Party.Current);
    }

    [Fact]
    public void AlterAndExitUpdatePartyAndSession()
    {
        var camp = new CampSession(
            new Party([
                CreateCharacter(1, "First"),
                CreateCharacter(2, "Second"),
            ]));
        var screen = new CampScreenSession(
            camp,
            new FixedRandom());

        screen.MoveSelection(6);
        screen.Activate();
        screen.MoveSelection(1);
        screen.Activate();

        Assert.Same(
            "Second",
            camp.Party.Members[0].Identity.Name);

        screen.Cancel();
        screen.MoveSelection(8);
        screen.Activate();

        Assert.True(screen.ExitRequested);
        Assert.False(camp.IsActive);
    }

    [Fact]
    public void MemorizeAndScribeSelectExactSpellEntries()
    {
        var mage = CreateCharacter(
            1,
            "Mage",
            CharacterClass.Cleric);
        mage.Progression.SetClassLevel(0, 1);
        mage.Abilities[Ability.Wisdom] = new(10, 10);
        mage.SpellSlots.Set(0, 1, 1);
        mage.Spells.SetKnown(new(1), true);
        var memorizeCamp = new CampSession(new Party([mage]));
        var memorize = new CampScreenSession(
            memorizeCamp,
            new FixedRandom());

        memorize.MoveSelection(2);
        memorize.Activate();
        Assert.Equal(CampScreenMode.Memorize, memorize.Mode);
        memorize.Activate();

        Assert.NotNull(mage.Spells.Memorized
            .Single(slot => slot?.Spell == new SpellId(1)));

        var cleric = CreateCharacter(
            2,
            "Cleric",
            CharacterClass.Mage);
        cleric.Progression.SetClassLevel(5, 1);
        CharacterCreationInitializationService.ApplyAlignment(
            cleric,
            0);
        cleric.Abilities[Ability.Intelligence] = new(10, 10);
        cleric.SpellSlots.Set(3, 1, 1);
        cleric.AddItem(new(
            new(1),
            "Scroll",
            new(40),
            new ScrollData(
                new(new(9), false),
                new(new(0), false),
                new(new(0), false)))
            {
                UnidentifiedMask = 0x20,
            });
        var scribe = new CampScreenSession(
            new CampSession(new Party([cleric])),
            new FixedRandom());

        scribe.MoveSelection(3);
        scribe.Activate();
        Assert.Equal(CampScreenMode.Scribe, scribe.Mode);
        scribe.Activate();

        var scroll = Assert.IsType<ScrollData>(
            cleric.Inventory[0].Variant);
        Assert.True(scroll.First.Pending);
    }

    private static Character CreateCharacter(
        int id,
        string name,
        CharacterClass characterClass =
            CharacterClass.Fighter) =>
        new(
            new(
                new(id),
                name,
                Race.Human,
                characterClass,
                0,
                0),
            new(),
            new());

    private sealed class FixedRandom : IRandom
    {
        public int Next(
            int minimumInclusive,
            int maximumInclusive) =>
            minimumInclusive;
    }
}
