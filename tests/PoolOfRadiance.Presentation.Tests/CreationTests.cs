using ModernGoldBox.Core.Items;
using ModernGoldBox.Core;
using ModernGoldBox.Presentation;
using ModernGoldBox.Presentation.Menus;
using PoolOfRadiance.Core.Characters;
using PoolOfRadiance.Formats.Characters;

namespace PoolOfRadiance.Presentation.Tests;

public sealed class CreationTests
{
    private sealed class HighDice : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) => maximumInclusive;
    }

    // OVL16.PAS:483-503 and 560-583: the race menu has no half-orc, and each race its own classes.
    [Fact]
    public void TheListsFollowThePicks()
    {
        var host = Host(Files());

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

        Assert.Equal("00", PoolOfRadianceSheet.Contents(character, new BaseItemTable([])).Abilities[0].ExceptionalText);
    }

    [Fact]
    public void ACharacterIsCreatedAddedAndTakenAdventuring()
    {
        var files = Files();
        var canvas = new IndexedCanvas(320, 200);
        var front = new PoolOfRadianceFrontEnd(
            new HighDice(), ExplorationScreenTests.Graphics(),
            new CanvasText(new byte[CanvasText.GlyphCount * 8]), files,
            new BaseItemTable([new BaseItem(0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0xFF, 0, 0)]));
        front.Start(canvas);
        void Type(string keys)
        {
            foreach (var key in keys)
            {
                front.PressKey(canvas, key, extended: false);
            }
        }

        // Create New Character: the first row of each list, keep the roll, the name, the icon editor, save.
        Type("\r\r\r\r\rNBORIN\rEYY");
        var saved = Assert.Single(files.List());
        Assert.Equal(("BORIN", "BORIN"), (saved.Stem, saved.Character.Name));

        // Add Character to Party is the second row with no party, then the first character, then Exit.
        front.PressKey(canvas, (char)80, extended: true);
        Type("\rAE");
        Assert.Equal("BORIN", Assert.Single(front.Party).Name);
        Assert.False(front.Begun);

        // View Character, Items, Ready.
        var member = (PoolCharacter)front.Party[0];
        member.Items.Add(new Item("", 0, [23, 0, 0], 0, 0, false, 0, false, 10, 0, 0, 0, 0, 0, null));
        // With a party, View Character is the fourth row and the cursor is still on the second; then pick the member.
        front.PressKey(canvas, (char)80, extended: true);
        front.PressKey(canvas, (char)80, extended: true);
        Type("\r\rIR");
        Assert.True(member.Items[0].Equipped);
    }

    // OVL16.PAS:202-203 offers Train in a hall only, and TrainCharacter (1198-1400) runs it.
    [Fact]
    public void AFighterTrainsInAHall()
    {
        var files = Files();
        var canvas = new IndexedCanvas(320, 200);
        var front = new PoolOfRadianceFrontEnd(
            new HighDice(), ExplorationScreenTests.Graphics(),
            new CanvasText(new byte[CanvasText.GlyphCount * 8]), files, new BaseItemTable([]))
        {
            TrainingHall = 8,
        };
        front.Start(canvas);
        void Type(string keys)
        {
            foreach (var key in keys)
            {
                front.PressKey(canvas, key, extended: false);
                front.Advance(canvas, 60_000);
            }
        }
        Type("\r\r\r\r\rNBORIN\rEYY");
        front.PressKey(canvas, (char)80, extended: true);
        Type("\rAE");
        var member = (PoolCharacter)front.Party[0];
        member.Experience = 2001;
        member.Coins[(int)CoinKind.Gold] = 1000;

        // Train Character is the fourth row with a party in a hall (there is no promotion) and the cursor is on the
        // second; pick the member, then yes to the question.
        front.PressKey(canvas, (char)80, extended: true);
        front.PressKey(canvas, (char)80, extended: true);
        Type("\r\rY");

        Assert.Equal(2, member.Level(CharacterClass.Fighter));
        Assert.Equal(0, member.Coins[(int)CoinKind.Gold]);
    }

    private static PoolOfRadianceCreationHost Host(PoolCharacterFiles files)
    {
        var text = new CanvasText(new byte[CanvasText.GlyphCount * 8]);
        return new PoolOfRadianceCreationHost(
            new HighDice(),
            ExplorationScreenTests.Graphics(),
            new CharacterSheetPanel(text, new PartyRosterPanel(text)),
            files,
            new BaseItemTable([]));
    }

    private static PoolCharacterFiles Files() => new(Directory.CreateTempSubdirectory("por-test-").FullName);
}
