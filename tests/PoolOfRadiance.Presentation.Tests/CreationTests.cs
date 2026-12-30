using ModernGoldBox.Core.Characters;
using PoolOfRadiance.Core.Items;
using ModernGoldBox.Core.Magic;
using ModernGoldBox.Core.Items;
using ModernGoldBox.Core;
using ModernGoldBox.Presentation;
using ModernGoldBox.Presentation.Menus;
using PoolOfRadiance.Core.Characters;
using PoolOfRadiance.Core.Combat;
using PoolOfRadiance.Core.Exploration;
using PoolOfRadiance.Formats.Characters;
using PoolOfRadiance.Formats.Saves;
using PoolOfRadiance.Formats.Scripting;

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

    // OVL19.PAS:255-259: $2A doubles the movement shown, $27 halves it.
    [Theory]
    [InlineData(12)]
    [InlineData(24, 0x2A)]
    [InlineData(6, 0x27)]
    [InlineData(12, 0x2A, 0x27)]
    public void TheSheetShowsHasteAndSlowInTheMovement(int shown, params int[] effects)
    {
        var character = new PoolCharacter();
        character.Movement = 12;
        character.Abilities[(int)Ability.Strength] = 10;
        foreach (var effect in effects)
        {
            character.Effects.Add(new Effect((byte)effect, 0, 0, 0));
        }

        Assert.Equal(shown, PoolOfRadianceSheet.Contents(character, new BaseItemTable([])).Movement);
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
            new BaseItemTable([new BaseItem(0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0xFF, 0, 0)]), Saves(), Exploration());
        front.Start(canvas);
        void Type(string keys)
        {
            foreach (var key in keys)
            {
                front.PressKey(canvas, key, extended: false);
            }
        }

        // Create New Character: the first row of each list, keep the roll, the name, the icon editor, save.
        Type("\r\r\r\r\rNBORIN\rHHBKEYY");
        var saved = Assert.Single(files.List());
        Assert.Equal(("BORIN", "BORIN"), (saved.Stem, saved.Character.Name));
        Assert.Equal((3, 2), (saved.Character.Head, saved.Character.Body));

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
            new CanvasText(new byte[CanvasText.GlyphCount * 8]), files, new BaseItemTable([]), Saves(), Exploration())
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
        Type("\r\r\r\r\rNBORIN\rKEYY");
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

    // OVL16.PAS:202 and 305-310: J offers Train outside a hall, free, with the cheat turned on, in the port by developer mode.
    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 2)]
    public void JTrainsForNothingOnlyInDeveloperMode(bool developer, int level)
    {
        var canvas = new IndexedCanvas(320, 200);
        var front = new PoolOfRadianceFrontEnd(
            new HighDice(), ExplorationScreenTests.Graphics(),
            new CanvasText(new byte[CanvasText.GlyphCount * 8]), Files(), new BaseItemTable([]), Saves(), Exploration())
        {
            DeveloperUnlocked = developer,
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
        Type("\r\r\r\r\rNBORIN\rKEYY");
        front.PressKey(canvas, (char)80, extended: true);
        Type("\rAE");

        // The fourth row is Train Character once the cheat is on, else View Character.
        Type("J");
        front.PressKey(canvas, (char)80, extended: true);
        front.PressKey(canvas, (char)80, extended: true);
        Type("\r\rY");

        Assert.Equal(level, ((PoolCharacter)front.Party[0]).Level(CharacterClass.Fighter));
    }

    // OVL16.PAS:162-290, RunCharacterMenu, opened by a script: Train Character is offered, and Begin Adventuring goes
    // back to the area.
    [Fact]
    public void ATrainingHallIsThePartyMenuUntilBeginAdventuring()
    {
        var canvas = new IndexedCanvas(320, 200);
        var front = new PoolOfRadianceFrontEnd(
            new HighDice(), ExplorationScreenTests.Graphics(),
            new CanvasText(new byte[CanvasText.GlyphCount * 8]), Files(), new BaseItemTable([]), Saves(), Exploration());
        front.Start(canvas);
        void Type(string keys)
        {
            foreach (var key in keys)
            {
                front.PressKey(canvas, key, extended: false);
                front.Advance(canvas, 60_000);
            }
        }
        void Down(int rows)
        {
            for (var row = 0; row < rows; row++)
            {
                front.PressKey(canvas, (char)80, extended: true);
            }
        }
        Type("\r\r\r\r\rNBORIN\rKEYY");
        Down(1);
        Type("\rAE");
        // Begin Adventuring, the eighth row outside a hall; the cursor is on the second.
        Down(6);
        Type("\r");
        Assert.True(front.Begun);
        var member = (PoolCharacter)front.Party[0];
        member.Experience = 2001;
        member.Coins[(int)CoinKind.Gold] = 1000;

        front.VisitHall(canvas, 8);
        Assert.True(front.InHall);
        Down(3);
        Type("\r\rY");
        Assert.Equal(2, member.Level(CharacterClass.Fighter));

        // Begin Adventuring, the ninth row in a hall; the cursor is on Train, the fourth.
        Down(5);
        Type("\r");

        Assert.False(front.InHall);
        Assert.Equal(0, front.TrainingHall);
    }

    // OVL05.PAS:315-380 and 475-558: the result, then the menu; Take gives the item, and leaving loses what is left.
    [Fact]
    public void FoundTreasureGivesExperienceAndItsItemsCanBeTaken()
    {
        var canvas = new IndexedCanvas(320, 200);
        var scripts = new PoolScriptMachine(new HighDice());
        var front = new PoolOfRadianceFrontEnd(
            new HighDice(), ExplorationScreenTests.Graphics(), new CanvasText(new byte[CanvasText.GlyphCount * 8]),
            Files(), new BaseItemTable([new BaseItem(0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0xFF, 0, 0)]), Saves(),
            Exploration(), scripts);
        front.Start(canvas);
        void Type(string keys)
        {
            foreach (var key in keys)
            {
                front.PressKey(canvas, key, extended: false);
                front.Advance(canvas, 60_000);
            }
        }
        Type("\r\r\r\r\rNBORIN\rKEYY");
        front.PressKey(canvas, (char)80, extended: true);
        Type("\rAE");
        var member = (PoolCharacter)front.Party[0];
        member.Items.Clear();
        var experience = member.Experience;
        scripts.Treasure.Money[(int)CoinKind.Gold] = 100;
        scripts.Treasure.Items.Add(new Item("", 0, [36, 0, 0], 1, 0, false, 0, false, 1, 0, 15, 0, 0, 0, null));
        scripts.Treasure.Items.Add(new Item("", 0, [36, 0, 0], 0, 0, false, 0, false, 1, 0, 15, 0, 0, 0, null));

        // OVL05.PAS:495-525: Detect casts the current member's Detect Magic and comes back to the treasure.
        member.MemorizedSpells[0] = new(11, false);
        var area = new NoView();
        front.FindTreasure(canvas, area);
        Assert.True(front.Visiting);
        // Enter on the result; Take, Items, the first one, out of the list and the Take menu; Exit, and do not go back.
        Type("\rD");
        // The casting's messages time out.
        for (var i = 0; i < 5; i++)
        {
            front.Advance(canvas, 60_000);
        }
        Assert.True(front.Visiting);
        Assert.DoesNotContain(member.MemorizedSpells, slot => slot.Spell == 11 && !slot.Pending);
        Assert.Contains(member.Effects, effect => effect.Id == PoolEffectTables.Id(5));
        Type("TIT\u001bEEN");
        // OVL05.PAS: the menu is over the loot screen (view mode 6), not the area's view.
        Assert.True(area.LootDrawn > 0);

        Assert.False(front.Visiting);
        Assert.Single(member.Items);
        Assert.Empty(scripts.Treasure.Items);
        Assert.True(member.Experience > experience);

        // After a fight the experience has been given already (OVL05.PAS:188-240), so the result only shows it.
        experience = member.Experience;
        scripts.Treasure.Money[(int)CoinKind.Gold] = 100;
        front.FindTreasure(canvas, new NoView(), new PoolBattleResult(false, false, true, 50, 0, []));
        Assert.True(front.Visiting);
        Assert.Equal(experience, member.Experience);
    }

    // OVL16.PAS:154-160 and OVL17.PAS:593-790: the party is saved to a lettered slot and read back into an empty party.
    [Fact]
    public void ASavedGameBringsThePartyBack()
    {
        var directory = Directory.CreateTempSubdirectory("por-test-").FullName;
        var files = new PoolCharacterFiles(directory);
        var canvas = new IndexedCanvas(320, 200);
        PoolOfRadianceFrontEnd Start(PartyExploration exploration)
        {
            var front = new PoolOfRadianceFrontEnd(
                new HighDice(), ExplorationScreenTests.Graphics(), new CanvasText(new byte[CanvasText.GlyphCount * 8]),
                files, new BaseItemTable([]), new PoolGameSaves(directory), exploration);
            front.Start(canvas);
            return front;
        }
        void Type(PoolOfRadianceFrontEnd front, string keys)
        {
            foreach (var key in keys)
            {
                front.PressKey(canvas, key, extended: false);
                front.Advance(canvas, 60_000);
            }
        }

        void Down(PoolOfRadianceFrontEnd front, int rows)
        {
            for (var row = 0; row < rows; row++)
            {
                front.PressKey(canvas, (char)80, extended: true);
            }
        }

        var first = Start(Exploration());
        Type(first, "\r\r\r\r\rNBORIN\rKEYY");
        first.PressKey(canvas, (char)80, extended: true);
        Type(first, "\rAE");
        // Save Current Game is the seventh row with a party and the cursor is on the second.
        Down(first, 5);
        Type(first, "\rC");
        Assert.Equal(['C'], new PoolGameSaves(directory).Existing());
        Assert.Empty(files.List());

        var exploration = Exploration();
        exploration.TurnAround();
        var second = Start(exploration);
        // Load Saved Game is the third row with no party.
        Down(second, 2);
        Type(second, "\rC");

        Assert.Equal("BORIN", Assert.Single(second.Party).Name);
        Assert.Equal((15, 1, 6), (exploration.Column, exploration.Row, exploration.Facing));
    }

    // OVL17.PAS:622-625: a game brings its script variables with it, and one saved before adventuring has none.
    [Fact]
    public void LoadingAGameBringsItsScriptVariables()
    {
        var saves = Saves();
        var scripts = new PoolScriptMachine(new HighDice());
        scripts.Load([0, 0, .. Enumerable.Repeat<byte[]>([0, 2, 0x14, 0x99], 5).SelectMany(entry => entry), 0]);
        scripts.Memory[0x4A00] = 7;
        var member = new PoolCharacter { Name = "ONE", Race = Race.Elf };
        member.ClassLevels[(int)CharacterClass.Thief] = 1;
        PoolCharacter[] party = [member];
        saves.Save('A', new(3, 3, 0, false, new long[7], party, Script: scripts.Memory.Snapshot()));
        saves.Save('B', new(3, 3, 0, false, new long[7], party));
        scripts.Memory[0x4A00] = 0;
        var canvas = new IndexedCanvas(320, 200);

        int Loaded(char slot)
        {
            var front = new PoolOfRadianceFrontEnd(
                new HighDice(), ExplorationScreenTests.Graphics(), new CanvasText(new byte[CanvasText.GlyphCount * 8]),
                new PoolCharacterFiles(Directory.CreateTempSubdirectory("por-test-").FullName), new BaseItemTable([]), saves,
                Exploration(), scripts);
            front.Start(canvas);
            // Load Saved Game is the third row with no party.
            foreach (var (key, extended) in new[] { ((char)80, true), ((char)80, true), ('\r', false), (slot, false) })
            {
                front.PressKey(canvas, key, extended);
                front.Advance(canvas, 60_000);
            }
            Assert.Single(front.Party);
            return scripts.Memory[0x4A00];
        }

        Assert.Equal(7, Loaded('A'));
        Assert.Equal(0, Loaded('B'));
    }

    // OVL16.PAS:949: a new character's strength is changed and kept from the main menu.
    [Fact]
    public void ANewCharacterIsModified()
    {
        var canvas = new IndexedCanvas(320, 200);
        var front = new PoolOfRadianceFrontEnd(
            new HighDice(), ExplorationScreenTests.Graphics(), new CanvasText(new byte[CanvasText.GlyphCount * 8]),
            Files(), new BaseItemTable([]), Saves(), Exploration());
        front.Start(canvas);
        void Type(string keys)
        {
            foreach (var key in keys)
            {
                front.PressKey(canvas, key, extended: false);
                front.Advance(canvas, 60_000);
            }
        }
        Type("\r\r\r\r\rNBORIN\rKEYY");
        front.PressKey(canvas, (char)80, extended: true);
        Type("\rAE");
        var member = (PoolCharacter)front.Party[0];
        var (strength, percentile) = (member.Abilities[(int)Ability.Strength], member.ExceptionalStrength);
        Assert.True(percentile > 0);

        // Modify Character is the third row and the cursor is on the second; pick the member, Subtract, Keep.
        front.PressKey(canvas, (char)80, extended: true);
        Type("\r\rSK");

        Assert.Equal((strength, (byte)(percentile - 1)), (member.Abilities[(int)Ability.Strength], member.ExceptionalStrength));
    }

    // OVL06.PAS:BuyItems and OVL04.PAS:ChargeForCure, on the shared shop and temple screen.
    [Fact]
    public void APartyBuysInAShopAndIsHealedInATemple()
    {
        var files = Files();
        var canvas = new IndexedCanvas(320, 200);
        var scripts = new PoolScriptMachine(new HighDice());
        var front = new PoolOfRadianceFrontEnd(
            new HighDice(), ExplorationScreenTests.Graphics(), new CanvasText(new byte[CanvasText.GlyphCount * 8]), files,
            new BaseItemTable([new BaseItem(0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0xFF, 0, 0)]), Saves(), Exploration(),
            scripts);
        front.Start(canvas);
        void Type(string keys)
        {
            foreach (var key in keys)
            {
                front.PressKey(canvas, key, extended: false);
                front.Advance(canvas, 60_000);
            }
        }
        Type("\r\r\r\r\rNBORIN\rKEYY");
        front.PressKey(canvas, (char)80, extended: true);
        Type("\rAE");
        var member = (PoolCharacter)front.Party[0];
        Array.Clear(member.Coins);
        member.Coins[(int)CoinKind.Gold] = 200;
        member.MaximumHitPoints = 20;
        member.CurrentHitPoints = 1;
        member.Items.Clear();
        scripts.Treasure.Items.Add(new Item("", 0, [36, 0, 0], 0, 0, false, 0, false, 1, 0, 15, 0, 0, 0, null));

        // Buy, the first item, leave the list, Exit.
        front.Visit(canvas, new NoView(), ShopTempleKind.Shop);
        Type("BBEE");
        Assert.False(front.Visiting);
        Assert.Single(member.Items);
        Assert.Equal(185, PoolCoins.GoldValue(member));

        // Heal, the third service (Cure Light Wounds, 100 gp), yes, leave the list, Exit.
        front.Visit(canvas, new NoView(), ShopTempleKind.Temple);
        Type("H");
        front.PressKey(canvas, (char)80, extended: true);
        front.PressKey(canvas, (char)80, extended: true);
        Type("HYEE");
        Assert.False(front.Visiting);
        Assert.Equal(85, PoolCoins.GoldValue(member));
        Assert.Equal(9, member.CurrentHitPoints);
    }

    private sealed class NoView : IPoolCampView
    {
        public int CampDrawn { get; private set; }

        public void DrawCamp(IndexedCanvas canvas, int current) => CampDrawn++;

        public int AreaDrawn { get; private set; }

        public void DrawArea(IndexedCanvas canvas) => AreaDrawn++;

        public void DrawLocation(IndexedCanvas canvas)
        {
        }

        public int LootDrawn { get; private set; }

        public void DrawLoot(IndexedCanvas canvas, int current) => LootDrawn++;

        public void DrawVisit(IndexedCanvas canvas, int current)
        {
        }
    }

    // OVL15.PAS:857-900, MakeCamp: rest, change the settings, save and go back to the area.
    [Fact]
    public void ThePartyRestsAndSavesInCamp()
    {
        var directory = Directory.CreateTempSubdirectory("por-test-").FullName;
        var saves = new PoolGameSaves(directory);
        var exploration = Exploration();
        var canvas = new IndexedCanvas(320, 200);
        var front = new PoolOfRadianceFrontEnd(
            new HighDice(), ExplorationScreenTests.Graphics(), new CanvasText(new byte[CanvasText.GlyphCount * 8]),
            new PoolCharacterFiles(directory), new BaseItemTable([default!, new(0, 1, 1, 6, 0, 0, 0, 0, 0, 1, 6, 0, 1, 0xFF, 0x04, 0)]), saves, exploration);
        front.Start(canvas);
        void Type(string keys)
        {
            foreach (var key in keys)
            {
                front.PressKey(canvas, key, extended: false);
                front.Advance(canvas, 60_000);
            }
        }
        Type("\r\r\r\r\rNBORIN\rKEYY");
        front.PressKey(canvas, (char)80, extended: true);
        Type("\rAE");
        var member = (PoolCharacter)front.Party[0];
        member.CurrentHitPoints = 1;

        // View from the area screen: the sheet's Items, Ready the item, and leave both.
        member.Items.Add(new("item", 1, [0, 0, 0], 0, 0, false, 0, false, 1, 0, 0, 0, 0, 0, null));
        front.View(canvas);
        Assert.True(front.Viewing);
        Type("IREE");
        Assert.False(front.Viewing);
        Assert.True(member.Items[0].Equipped);

        // OVL19.PAS:413-545: Trade chooses the member on the screen the sheet was opened from, not over the sheet.
        member.Items[0].Equipped = false;
        var area = new NoView();
        front.View(canvas, around: area);
        Type("IT");
        Assert.Equal(1, area.AreaDrawn);
        front.PressKey(canvas, (char)27, extended: false);
        Type("EE");
        Assert.False(front.Viewing);
        member.Items.Clear();

        // OVL19.PAS:332-376: View's Spells lists what is memorized; Escape returns to the sheet.
        member.MemorizedSpells[0] = new(3, false);
        front.View(canvas);
        Type("S");
        Assert.True(front.Viewing);
        front.PressKey(canvas, (char)27, extended: false);
        Assert.True(front.Viewing);
        front.PressKey(canvas, 'E', extended: false);
        Assert.False(front.Viewing);
        Assert.Contains(member.MemorizedSpells, slot => slot.Spell == 3);
        member.MemorizedSpells[0] = default;

        // OVL14.PAS:366-368: the area screen's Cast opens the camp's casting, and Escape leaves it.
        front.Cast(canvas);
        Assert.True(front.Viewing);
        for (var update = 0; update < 3; update++)
        {
            front.Advance(canvas, 60_000);
        }
        front.PressKey(canvas, (char)27, extended: false);
        Assert.False(front.Viewing);

        // Items, Use on a readied scroll of Bless: it is picked, cast on the party and gone from the scroll.
        var scroll = new Item(
            "scroll", 1, [0, 0xD2, 0], 0, 0, true, 0, false, 1, 0, 0, 0, 0, 0, [new(1, false)]);
        member.Items.Add(scroll);
        front.View(canvas);
        Type("IU\r");
        for (var update = 0; update < 10; update++)
        {
            front.Advance(canvas, 60_000);
        }
        Assert.Contains(member.Effects, effect => effect.Id == (byte)EffectKind.Bless);
        // Its last spell takes the scroll with it, and a member with no items is back at the sheet.
        Assert.Empty(member.Items);
        Type("E");
        Assert.False(front.Viewing);
        member.Effects.Clear();

        member.SpellSlots[0][0] = 1;
        member.KnownSpells[1] = true;
        front.Encamp(canvas, new NoView());

        // Magic, Memorize: take Bless, leave the list, keep it; then rest the four and a quarter hours it needs.
        Type("MMM");
        front.PressKey(canvas, 'E', extended: false);
        front.Advance(canvas, 60_000);
        Type("KRR");
        for (var update = 0; update < 1000; update++)
        {
            front.Advance(canvas, 1000);
        }
        Assert.Equal(new StoredSpell(1, false), member.MemorizedSpells[^1]);

        // Cast, on the Magic menu still up: Bless takes the whole party, and waits for the next rest to be cast again.
        Type("C\r");
        for (var update = 0; update < 10; update++)
        {
            front.Advance(canvas, 60_000);
        }
        Assert.Equal(new StoredSpell(1, true), member.MemorizedSpells[^1]);
        Assert.Contains(member.Effects, effect => effect.Id == (byte)EffectKind.Bless);
        Type("E");

        // Rest: pick days, add one, rest until the camp menu is back.
        Type("RDAR");
        for (var update = 0; update < 1000; update++)
        {
            front.Advance(canvas, 1000);
        }
        Assert.Equal(2, member.CurrentHitPoints);
        Assert.Equal(1, exploration.Clock[GameClockUnit.Day]);

        // Fix, on the camp menu: the cleric's slot heals without the player resting.
        member.MaximumHitPoints = 20;
        member.CurrentHitPoints = 1;
        Type("F");
        for (var update = 0; update < 1000; update++)
        {
            front.Advance(canvas, 1000);
        }
        Assert.InRange(member.CurrentHitPoints, 2, 9);
        member.CurrentHitPoints = 2;

        // Alter, Level, Champion; then Exit Alter.
        Type("ALCE");
        Assert.Equal(5, front.Difficulty);

        // Alter, Icon: Parts, Head, Next, Keep, leave both menus and keep the icon; then Exit Alter.
        Type("AIPHNKEEYE");
        Assert.Equal((1, 0), (member.IconHead, member.IconBody));

        // Save to slot B, do not quit, and leave camp.
        Type("SBNE");

        Assert.False(front.Camping);
        Assert.False(front.Exited);
        var save = saves.Load('B');
        // DECIDED (user, 2026-12-29): message pacing is DKK's, so a new game's speed is 4.
        Assert.Equal((5, 4, 2), (save.Difficulty, save.GameSpeed, (int)save.Party[0].CurrentHitPoints));
        Assert.Equal((1, "91A2B3C4E6F7"), (save.Party[0].IconHead, Convert.ToHexString(save.Party[0].IconColors)));
    }

    private static PoolGameSaves Saves() => new(Directory.CreateTempSubdirectory("por-test-").FullName);

    private static PartyExploration Exploration() => new((_, _, _) => 1);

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
