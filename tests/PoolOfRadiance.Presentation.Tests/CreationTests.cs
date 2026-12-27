using ModernGoldBox.Core;
using ModernGoldBox.Presentation;
using ModernGoldBox.Presentation.Menus;
using PoolOfRadiance.Core.Characters;

namespace PoolOfRadiance.Presentation.Tests;

public sealed class CreationTests
{
    private sealed class HighDice : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) => maximumInclusive;
    }

    private sealed class Store : IPoolCharacterStore
    {
        public List<PoolCharacter> Saved { get; } = [];

        public string? Save(PoolCharacter character, bool overwrite)
        {
            Saved.Add(character.Clone());
            return null;
        }
    }

    // OVL16.PAS:483-503 and 560-583: the race menu has no half-orc, and each race its own classes.
    [Fact]
    public void TheListsFollowThePicks()
    {
        var host = Host(new Store());

        Assert.Equal(["Dwarf", "Elf", "Gnome", "Half-Elf", "Halfling", "Human"], host.List(0)!.Choices);
        host.Choose(0, 0);
        host.Choose(1, 1);
        Assert.Equal(["Fighter", "Thief", "Fighter/Thief"], host.List(2)!.Choices);
        host.Choose(2, 0);
        host.Choose(3, 0);
        Assert.Equal((Race.Dwarf, Sex.Female, ClassCombination.Fighter, Alignment.LawfulGood),
            (host.Character.Race, host.Character.Sex, host.Character.Classes, host.Character.Alignment));
        Assert.Null(host.List(4));
    }

    // OVL19.PAS:267-305.
    [Fact]
    public void TheSheetWritesAHundredPercentStrengthAsTwoZeros()
    {
        var character = new PoolCharacter { ExceptionalStrength = 100 };
        character.Abilities[(int)Ability.Strength] = 18;

        Assert.Equal("00", PoolOfRadianceSheet.Contents(character).Abilities[0].ExceptionalText);
    }

    [Fact]
    public void TheSharedScreenCreatesAndSavesACharacter()
    {
        var store = new Store();
        var canvas = new IndexedCanvas(320, 200);
        var text = new CanvasText(new byte[CanvasText.GlyphCount * 8]);
        var screen = new CharacterCreationScreen(text, InterfaceState.MainMenu, Host(store));
        screen.Open(canvas);

        // The first row of each list, keep the roll, the name, leave the icon editor, keep the icon and save.
        foreach (var key in "\r\r\r\rNBORIN\rEYY")
        {
            screen.PressKey(canvas, key, extendedKey: false);
        }

        var saved = Assert.Single(store.Saved);
        Assert.Equal("BORIN", saved.Name);
        Assert.Equal(Race.Dwarf, saved.Race);
        Assert.False(screen.IsOpen);
    }

    private static PoolOfRadianceCreationHost Host(Store store)
    {
        var text = new CanvasText(new byte[CanvasText.GlyphCount * 8]);
        return new PoolOfRadianceCreationHost(
            new HighDice(),
            ExplorationScreenTests.Graphics(),
            new CharacterSheetPanel(text, new PartyRosterPanel(text)),
            store);
    }
}
