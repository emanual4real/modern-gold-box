using ModernGoldBox.Core.Magic;
using PoolOfRadiance.Formats.Characters;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core;
using ModernGoldBox.Core.Items;
using PoolOfRadiance.Core.Characters;
using ModernGoldBox.Formats;
using ModernGoldBox.Scripting;
using PoolOfRadiance.Formats.Scripting;

namespace PoolOfRadiance.Formats.Tests;

public sealed class PoolScriptMachineTests
{
    private const ushort Out = 0x4C40;
    private const ushort Main = 0x9914;

    // OVL07.PAS:134-180: the header's five addresses, in order, and the words a new script resets.
    [Fact]
    public void ALoadedScriptRunsFromItsEntryPointsWithItsOwnVariablesCleared()
    {
        var machine = new PoolScriptMachine(new Highest());
        machine.Memory[0x4A00] = 7;
        machine.Memory[0x6E82] = 7;
        machine.Memory[0x4A20] = 7;
        machine.Load(Block([.. Save(1, Out), 0x00]));

        _ = machine.Run(PoolScriptEntry.Initial).ToArray();

        Assert.Equal(
            [1, 0, 0, 7, 0xFF, 1],
            new[] { Out, (ushort)0x4A00, (ushort)0x6E82, (ushort)0x4A20, (ushort)0x6DE1, (ushort)0x49E6 }.Select(a => (int)machine.Memory[a]));
    }

    // OVL16.PAS:276-279 with OVL07.PAS:165-177: a game saved in play keeps its script and the script's variables.
    [Fact]
    public void AResumedScriptKeepsItsVariablesAndItsBytes()
    {
        var saved = new PoolScriptMachine(new Highest());
        saved.Load(Block([.. Save(5, Out), 0x00]));
        saved.Memory[0x4A00] = 7;
        saved.Memory[0x6E82] = 7;

        var machine = new PoolScriptMachine(new Highest());
        machine.Load(Block([0x00]));
        machine.Resume(saved.Memory.Snapshot());
        _ = machine.Run(PoolScriptEntry.Initial).ToArray();

        Assert.Equal((5, 7, 7), (machine.Memory[Out], machine.Memory[0x4A00], machine.Memory[0x6E82]));
    }

    [Fact]
    public void ARestartedScriptHasNoVariablesLeft()
    {
        var machine = Run([.. Save(5, Out), 0x00]);
        machine.Memory[0x4A20] = 7;

        machine.Restart();

        Assert.Equal((0, 0), (machine.Memory[Out], machine.Memory[0x4A20]));
    }

    // OVL03.PAS:ReturnCommand (657-670).
    [Fact]
    public void AReturnWithNoCallGoesOnWithTheNextCommand()
    {
        var machine = Run([0x13, .. Save(1, Out), 0x00]);

        Assert.Equal(1, machine.Memory[Out]);
    }

    // OVL03.PAS:ArithmeticCommand (312-336): a word answer, and no remainder is kept.
    [Fact]
    public void AnAnswerIsAWord()
    {
        var machine = Run([0x07, .. Word(300), .. Byte(3), .. At(Out), 0x00]);

        Assert.Equal(900, machine.Memory[Out]);
    }

    // OVL07.PAS:ReadVmWord (597-638): the party's place, the facing as a quarter turn.
    [Fact]
    public void AScriptReadsAndMovesTheParty()
    {
        var machine = new PoolScriptMachine(new Highest());
        machine.Memory.Column = 3;
        machine.Memory.Facing = MapFacing.South;
        machine.Load(Block(
        [
            0x09, .. At(0xC04B), .. At(Out),
            0x09, .. At(0xC04D), .. At(Out + 1),
            0x09, .. Byte(12), .. At(0xC04C),
            0x09, .. Byte(5), .. At(0xC04D),
            0x00,
        ]));

        _ = machine.Run(PoolScriptEntry.Step).ToArray();

        Assert.Equal((3, 2), (machine.Memory[Out], machine.Memory[Out + 1]));
        Assert.Equal((12, MapFacing.East, true), (machine.Memory.Row, machine.Memory.Facing, machine.Memory.PartyMoved));
    }

    // OVL07.PAS:ReadVmString and WriteVmString (641-780): a character in each word, up to a 0.
    [Fact]
    public void AStringIsStoredOneCharacterToAWordAndCompared()
    {
        // "AB" packed: two 6-bit codes, 1 and 2.
        byte[] text = [0x80, 2, 0x04, 0x20];
        var machine = Run(
        [
            0x09, .. text, .. At(Out),
            0x03, .. StringAt(Out), .. text,
            0x16, .. Save(1, Out + 8),
            0x00,
        ]);

        Assert.Equal(('A', 'B', 0, 1), ((char)machine.Memory[Out], (char)machine.Memory[Out + 1],
            (int)machine.Memory[Out + 2], (int)machine.Memory[Out + 8]));
    }

    // OVL07.PAS:SkipCommand (1033-1057): command 54 is skipped with one operand, so its second is run as commands.
    [Fact]
    public void ASkippedCommandIsReadPastAsTheOriginalDoes()
    {
        // Skipped: command 54 and one operand. What is left, 00 00, ends the script.
        var machine = Run([0x03, .. Byte(1), .. Byte(2), 0x16, 54, .. Byte(1), .. Byte(1), .. Save(1, Out), 0x00]);

        Assert.Equal(0, machine.Memory[Out]);
    }

    [Fact]
    public void ACommandThatIsNotImplementedStopsTheScript() =>
        // Command 32 with block 25, which this machine does not have.
        Assert.Throws<NotSupportedException>(() => Run([0x20, .. Byte(25), 0x00]));

    // OVL03.PAS:ShowSpecialScreenCommand (2091-2118) and OVL16.PAS:45: screen 0 is the party menu, which trains the
    // classes of word $6DA8.
    [Fact]
    public void ScreenZeroOpensATrainingHall()
    {
        var machine = new PoolScriptMachine(new Highest());
        machine.Load(Block([.. Save(0x4A, 0x6DA8), 0x38, .. Byte(0), 0x00]));

        var hall = Assert.IsType<TrainingHallEvent>(Assert.Single(machine.Run(PoolScriptEntry.Step)));

        Assert.Equal(0x4A, hall.Classes);
    }

    // The camp ends the script (EndCommand), so what follows does not run.
    [Fact]
    public void ScreenNineMakesCampAndEndsTheScript()
    {
        var machine = new PoolScriptMachine(new Highest());
        machine.Load(Block([0x38, .. Byte(9), .. Save(1, Out), 0x00]));

        Assert.IsType<CampVisitEvent>(Assert.Single(machine.Run(PoolScriptEntry.Step)));
        Assert.Equal(0, machine.Memory[Out]);
    }

    // OVL03.PAS:AddLootCommand (1300-1425) lays out the coins and an item block, each item before the last;
    // RunAreaEventCommand (1189-1232) then opens the shop asked for in word $6E6C, or the temple in $6DE2, and leaves
    // only the searching bit of word $6DCA.
    [Theory]
    [InlineData(0x6E6C, typeof(ShopVisitEvent))]
    [InlineData(0x6DE2, typeof(TempleVisitEvent))]
    public void AShopOrTempleIsOpenedOverTheTreasure(int request, Type visit)
    {
        var machine = new PoolScriptMachine(new Highest());
        machine.ItemBlocks = (tileSet, number) => tileSet == 3 && number == 5
            ? [Thing("first"), Thing("second")]
            : null;
        machine.Load(Block(
        [
            .. Save(1, request), .. Save(3, 0x6DCA),
            39, .. Byte(0), .. Byte(0), .. Byte(0), .. Byte(9), .. Byte(0), .. Byte(0), .. Byte(0), .. Byte(5),
            36, 0x00,
        ]));

        var events = machine.Run(PoolScriptEntry.Step).ToArray();

        Assert.IsType(visit, Assert.Single(events));
        Assert.Equal(["second", "first"], machine.Treasure.Items.Select(item => item.Name));
        Assert.Equal((9L, 0, 1), (machine.Treasure.Money[3], (int)machine.Memory[(ushort)request], (int)machine.Memory[0x6DCA]));
    }

    // OVL03.PAS:1360-1403: from $80 the block number counts random items. The highest dice make a kind 'E' from the row
    // at $81.
    [Fact]
    public void RandomTreasureIsRolled()
    {
        var machine = new PoolScriptMachine(new Highest());
        machine.Load(Block(
        [
            39, .. Byte(0), .. Byte(0), .. Byte(0), .. Byte(0), .. Byte(0), .. Byte(0), .. Byte(0), .. Byte(0x82),
            0x00,
        ]));

        _ = machine.Run(PoolScriptEntry.Step).ToArray();

        Assert.Equal([0x45, 0x45], machine.Treasure.Items.Select(item => (int)item.Type));
    }

    // OVL03.PAS:ClearEncounterCommand (command 28) frees the treasure.
    [Fact]
    public void ClearingTheEncounterClearsTheTreasure()
    {
        var machine = new PoolScriptMachine(new Highest());
        machine.Treasure.Items.Add(Thing("old"));
        machine.Treasure.Money[3] = 4;
        machine.Load(Block([28, 0x00]));

        _ = machine.Run(PoolScriptEntry.Step).ToArray();

        Assert.Equal((0, false), (machine.Treasure.Items.Count, machine.Treasure.HasMoney));
    }

    // OVL03.PAS:RunAreaEventCommand and OVL05.PAS:662-705: with no shop, temple or monsters the treasure is found;
    // EndBattle clears its words and the first member is selected.
    [Fact]
    public void AnAreaEventWithoutAShopOrTempleFindsTheTreasure()
    {
        var party = new Party("ONE", "TWO") { Selected = 1 };
        var machine = new PoolScriptMachine(new Highest());
        machine.Memory.Party = party;
        machine.Load(Block([.. Save(1, 0x6DE3), 36, 0x00]));

        var raised = machine.Run(PoolScriptEntry.Step).ToArray();

        Assert.IsType<TreasureFoundEvent>(Assert.Single(raised));
        Assert.Equal((0, 0), (machine.Memory[0x6DE3], party.Selected));
    }

    private static Item Thing(string name) => new(name, 1, [0, 0, 0], 0, 0, false, 0, false, 1, 0, 1, 0, 0, 0, null);

    // OVL03.PAS:ShowTextCommand (635-655), NewLineCommand and PauseCommand: a number is shown as its text.
    [Fact]
    public void TextNewLinesAndPausesAreShown()
    {
        // "AB" packed: two 6-bit codes, 1 and 2.
        var events = Events([18, 0x80, 2, 0x04, 0x20, 51, 17, .. Word(300), 58, 49, 14, .. Byte(7), 0x00]);

        Assert.Equal(
            [new TextEvent("AB", true), new NewLineEvent(), new TextEvent("300", false), new PauseEvent(), new PictureEvent(255), new PictureEvent(7)],
            events);
    }

    // OVL03.PAS:ChooseFromListCommand and AskMenuCommand (855-953): the choice is stored at the first operand.
    [Theory]
    [InlineData(43, false)]
    [InlineData(21, true)]
    public void AMenuStoresTheChoice(byte command, bool list)
    {
        byte[] option = [0x80, 2, 0x04, 0x20];
        byte[] head = list ? [.. At(Out), .. option, .. Byte(2)] : [.. At(Out), .. Byte(2)];
        var machine = new PoolScriptMachine(new Highest());
        machine.Load(Block([command, .. head, .. option, .. option, 0x00]));

        foreach (var item in machine.Run(PoolScriptEntry.Step))
        {
            var menu = Assert.IsType<MenuEvent>(item);
            Assert.Equal((list, list ? "AB" : "", 2), (menu.Vertical, menu.Prompt, menu.Options.Count));
            menu.Choice = 1;
        }

        Assert.Equal(1, machine.Memory[Out]);
    }

    // OVL03.PAS:ReadNumberCommand and ReadStringCommand (597-633): an empty line is stored as a space.
    [Fact]
    public void TypedAnswersAreStored()
    {
        var machine = new PoolScriptMachine(new Highest());
        machine.Load(Block([15, .. Byte(0), .. At(Out), 16, .. Byte(0), .. At(Out + 1), 0x00]));

        foreach (var item in machine.Run(PoolScriptEntry.Step))
        {
            if (item is InputNumberEvent number)
            {
                number.Value = 40_000;
            }
        }

        Assert.Equal((40_000, ' '), ((int)machine.Memory[Out], (char)machine.Memory[Out + 1]));
    }

    // OVL03.PAS:ShowEncounterCommand and ApproachEncounterCommand (418-558) with OVL07.PAS:OpenStepsAhead: the distance is the
    // open cells ahead, at most 2 and at most the command's limit, and each approach takes one off until the party is next to it.
    [Theory]
    [InlineData(5, new[] { 2, 1, 0 })]
    [InlineData(1, new[] { 1, 0 })]
    public void AnEncounterIsShownAndComesNearer(byte limit, int[] distances)
    {
        var machine = new PoolScriptMachine(new Highest());
        machine.Load(Block([12, .. Byte(8), .. Byte(limit), .. Byte(9), 13, 13, 13, 0x00]));

        var shown = machine.Run(PoolScriptEntry.Step).Cast<MonsterEvent>().ToArray();

        Assert.Equal(distances.Select(d => new MonsterEvent(8, 9, (byte)d)), shown);
    }

    [Fact]
    public void AWallAheadPutsAnEncounterNextToTheParty()
    {
        var machine = new PoolScriptMachine(new Highest()) { WallAt = (_, _, _) => 1 };
        machine.Load(Block([12, .. Byte(8), .. Byte(5), .. Byte(9), 0x00]));

        Assert.Equal([new MonsterEvent(8, 9, 0)], machine.Run(PoolScriptEntry.Step).ToArray());
    }

    // OVL07.PAS:GetCharacterVar, SetCharacterVar and ReadVmString (373-515, 741).
    [Fact]
    public void TheSelectedMembersFieldsAreBehindTheSecondBlock()
    {
        var party = new Party("ONE", "TWO") { Selected = 1 };
        party.Members[1].Abilities[(int)Ability.Charisma] = 16;
        party.Members[1].Coins[(int)CoinKind.Gold] = 30;
        var memory = new PoolScriptMemory { Party = party };

        memory[0x6BC3] = 9;
        memory.WriteString(0x6B00, "NEW NAME");

        Assert.Equal((50, 30, 1), (memory[0x6DCF], memory[0x6BC1], memory[0x6DB4]));
        Assert.Equal(("NEW NAME", 9), (party.Members[1].Name, party.Members[1].Coins[(int)CoinKind.Platinum]));
        Assert.Equal("NEW NAME", memory.ReadString(0x6B00));
    }

    // OVL03.PAS:SelectCharacterCommand (379-415) and EndCommand: the selection lasts until the script ends.
    [Fact]
    public void ASelectedMemberIsSelectedUntilTheScriptEnds()
    {
        var party = new Party("ONE", "TWO", "SIX");
        var machine = Run([10, .. Byte(2), 0x09, 1, 0xB4, 0x6D, .. At(Out), 10, .. Byte(9), 0x00], party);

        Assert.Equal((2, 0), ((int)machine.Memory[Out], party.Selected));
    }

    [Fact]
    public void AMemberMarkedAsGoneIsRemoved()
    {
        var party = new Party("ONE", "TWO");
        Run([10, .. Byte(1), 0x09, .. Byte(0), .. At(0x6C00), 0x09, .. Byte(0), .. At(0x6B00), 10, .. Byte(0x81), 0x00], party);

        Assert.Equal(["ONE"], party.Members.Select(member => member.Name));
    }

    // OVL03.PAS:1432-1464 and OVL07.PAS:986-1028: half the money, and each item lost on a roll within the chance, which a
    // heavy item lowers for those after it. The dice roll their highest, 100.
    [Theory]
    [InlineData(0, 50, 100)]
    [InlineData(1, 50, 50)]
    public void MoneyAndItemsAreLost(byte mode, int first, int second)
    {
        var party = new Party("ONE", "TWO");
        foreach (var member in party.Members)
        {
            member.Coins[(int)CoinKind.Gold] = 100;
        }

        Run([40, .. Byte(mode), .. Byte(50), .. Byte(0), 0x00], party);

        Assert.Equal((first, second), ((int)party.Members[0].Coins[(int)CoinKind.Gold], (int)party.Members[1].Coins[(int)CoinKind.Gold]));
    }

    [Fact]
    public void AHeavyItemAndThoseAfterItAreHarderToLose()
    {
        var party = new Party("ONE");
        party.Members[0].Items.AddRange([Carried(1, 10), Carried(2, 30), Carried(3, 10)]);

        // Chance 100: the first item goes, and the heavy one brings the chance to 50 for itself and the last.
        Run([40, .. Byte(0), .. Byte(100), .. Byte(0), 0x00], party);

        Assert.Equal([2, 3], party.Members[0].Items.Select(item => (int)item.Type));
        Assert.Equal(1, party.Changed);
    }

    [Fact]
    public void APartyMemberIsAskedFor() =>
        Assert.Equal([new WhoEvent("7")], Events([57, .. Byte(7), 0x00]));

    // OVL03.PAS:StartEclBlock (709-730): the block of the tile set the script chose takes over with its own variables
    // cleared, seeing the block it came from, and a saved game comes back to it.
    [Fact]
    public void AScriptStartsAnotherBlock()
    {
        var asked = new List<(int, byte)>();
        var machine = new PoolScriptMachine(new Highest())
        {
            Blocks = (tileSet, number) =>
            {
                asked.Add((tileSet, number));
                return Block([0x09, 1, 0xF2, 0x49, .. At(Out), 0x00]);
            },
        };
        machine.Load(Block([0x09, .. Byte(4), .. At(0x6E12), 32, .. Byte(21), .. Save(9, Out), 0x00]));
        machine.Memory[0x4A00] = 7;

        machine.BeginCommand();
        _ = machine.Run(PoolScriptEntry.Step).ToArray();
        Assert.Equal((true, 21, 0), (machine.BlockStarted, machine.Block, machine.Memory[0x4A00]));
        _ = machine.Run(PoolScriptEntry.Step).ToArray();

        Assert.Equal([(4, (byte)21)], asked);
        Assert.Equal(0, machine.Memory[Out]);
        var resumed = new PoolScriptMachine(new Highest());
        resumed.Resume(machine.Snapshot());
        Assert.Equal((21, 4), (resumed.Block, resumed.Memory.TileSet));
    }

    // A block the archive does not have leaves the party where it is.
    [Fact]
    public void ABlockThatCannotStartStopsTheScript()
    {
        var machine = new PoolScriptMachine(new Highest());
        machine.Load(Block([0x09, .. Byte(7), .. At(0x6E12), 32, .. Byte(99), 0x00]));

        Assert.Throws<NotSupportedException>(() => machine.Run(PoolScriptEntry.Step).ToArray());
        Assert.Equal((0, 3), (machine.Block, machine.Memory.TileSet));
    }

    // OVL03.PAS:2257-2278: blocks 25 to 27 show pages of the map of the land, unless word $49E6 asks for the 3D view.
    [Fact]
    public void ALandBlockShowsItsPageOfTheMap()
    {
        var machine = new PoolScriptMachine(new Highest()) { Blocks = (_, block) => block == 26 ? Block([0x00]) : null };
        machine.Load(Block([32, .. Byte(26), 0x00]));

        _ = machine.Run(PoolScriptEntry.Step).ToArray();
        Assert.Null(machine.LandPage);
        machine.Memory[0x49E6] = 0;
        Assert.Equal(1, machine.LandPage);
    }

    // OVL03.PAS:ComputePartyValueCommand and CheckPartyHasRangerCommand.
    [Fact]
    public void ThePartysStrengthAndRangerAreAsked()
    {
        var party = new Party("ONE", "TWO");
        party.Members[0].CurrentHitPoints = 30;
        party.Members[1].CurrentHitPoints = 25;
        party.Members[1].Classes = ClassCombination.ClericRanger;

        var machine = Run([29, .. At(Out), 34, .. At(Out + 1), .. At(Out + 2), 0x00], party);

        Assert.Equal((5, 1, 0), ((int)machine.Memory[Out], (int)machine.Memory[Out + 1], (int)machine.Memory[Out + 2]));
    }

    // OVL03.PAS:ScanPartyCommand: an effect is looked for, or the movement's range is stored.
    [Fact]
    public void ThePartyIsScanned()
    {
        var party = new Party("ONE", "TWO");
        party.Members[0].Combat.Movement = 6;
        party.Members[1].Combat.Movement = 12;
        // The script names PoR's effect 9, which the character keeps under its shared number.
        party.Members[1].Effects.Add(new((byte)EffectKind.ProtectionFromGood, 0, 0, 0));
        byte[] addresses = [.. At(Out), .. At(Out + 1), .. At(Out + 2), .. At(Out + 3)];

        var movement = Run([30, .. At(0x6C1B), .. Byte(0), .. addresses, 0x00], party);
        Assert.Equal((6, 12, 9, 0), Four(movement));

        var effect = Run([30, .. Byte(0), .. Byte(9), .. addresses, 0x00], party);
        Assert.Equal((0, 0, 0, 1), Four(effect));

        static (int, int, int, int) Four(PoolScriptMachine machine) =>
            (machine.Memory[Out], machine.Memory[Out + 1], machine.Memory[Out + 2], machine.Memory[Out + 3]);
    }

    // OVL03.PAS:ComparePartyItemCommand, then the run-if-equal command (22).
    [Theory]
    [InlineData(4, 1)]
    [InlineData(5, 0)]
    public void AnItemIsLookedFor(byte kind, int result)
    {
        var party = new Party("ONE");
        party.Members[0].Items.Add(Carried(4, 1));

        var machine = Run([50, .. Byte(kind), 22, .. Save(1, Out), 0x00], party);

        Assert.Equal(result, machine.Memory[Out]);
    }

    // OVL03.PAS:PassTimeCommand.
    [Fact]
    public void TimePassesAndTheClocksWordsFollow()
    {
        var party = new Party("ONE");

        var machine = Run([52, .. Byte(7), 0x00], party);

        Assert.Equal((7, 7), (party.Passed, (int)machine.Memory[0x49C7]));
    }

    private static Item Carried(int type, int weight) => new("", (byte)type, [0, 0, 0], 0, 0, false, 0, false, (ushort)weight, 1, 0, 0, 0, 0, null);

    // OVL03.PAS:440-541: at least one monster a group, and no more than 63 in all; command 28 drops them (955-978).
    // The copies take each item to the front of their lists.
    [Fact]
    public void MonstersGatherForAFightAndClearingDropsThem()
    {
        var machine = WithMonsters();
        machine.Load(Block(
            [11, .. Byte(5), .. Byte(0), .. Byte(9), 11, .. Byte(6), .. Byte(100), .. Byte(8), 11, .. Byte(7), .. Byte(1), .. Byte(8), 0x00]));

        _ = machine.Run(PoolScriptEntry.Step).ToArray();

        Assert.Equal([(1, 9, "5"), (62, 8, "6")], machine.EncounterMonsters.Select(
            group => (group.Members.Count, (int)group.Picture, group.Members[0].Name)));
        var members = machine.EncounterMonsters[1].Members;
        Assert.Equal(["a", "b"], members[0].Items.Select(item => item.Name));
        Assert.Equal(["b", "a"], members[1].Items.Select(item => item.Name));
        Assert.NotSame(members[1].Items[0], members[2].Items[0]);

        machine.Load(Block([28, 0x00]));
        _ = machine.Run(PoolScriptEntry.Step).ToArray();
        Assert.Empty(machine.EncounterMonsters);
    }

    // DKK eclvm.pas:405-415 (user, 2026-12-29): an enemy of 10 hit points has 5, 10 or 15 at difficulty 1, 3 or 5.
    [Theory]
    [InlineData(1, 1, 5)]
    [InlineData(3, 1, 10)]
    [InlineData(5, 1, 15)]
    [InlineData(5, 0, 10)]
    public void TheDifficultyScalesAnEnemysHitPoints(byte difficulty, byte side, byte expected)
    {
        var machine = new PoolScriptMachine(new Highest())
        {
            Difficulty = () => difficulty,
            Monsters = (_, _) => new PoolCharacter { Side = side, CurrentHitPoints = 10, MaximumHitPoints = 10 },
        };
        machine.Load(Block([11, .. Byte(5), .. Byte(2), .. Byte(9), 0x00]));

        _ = machine.Run(PoolScriptEntry.Step).ToArray();

        Assert.All(Assert.Single(machine.EncounterMonsters).Members,
            monster => Assert.Equal((expected, expected), (monster.CurrentHitPoints, monster.MaximumHitPoints)));
    }

    // A monster is named for its number and carries two items.
    private static PoolScriptMachine WithMonsters() => new(new Highest())
    {
        Monsters = (_, number) =>
        {
            var monster = new PoolCharacter { Name = number.ToString() };
            monster.Items.AddRange([Thing("a"), Thing("b")]);
            return monster;
        },
    };

    // OVL03.PAS:390-401: the monsters follow the members in the list, so a script sets one up by its place there; a place
    // past the end keeps the selection. New Phlan's brawl makes its allies this way ($B2 is run by the computer).
    [Fact]
    public void AScriptSelectsAMonsterByItsPlaceAfterTheMembers()
    {
        var party = new Party("ONE", "TWO");
        var machine = WithMonsters();
        machine.Memory.Party = party;
        machine.Load(Block([11, .. Byte(5), .. Byte(1), .. Byte(9), 10, .. Byte(2), .. Save(0xB2, 0x6BB8), 10, .. Byte(40),
            .. Save(0x80, 0x6C0C), 0x00]));

        _ = machine.Run(PoolScriptEntry.Step).ToArray();

        var monster = Assert.Single(Assert.Single(machine.EncounterMonsters).Members);
        Assert.Equal((0xB2, 0), (monster.Npc, (int)monster.Side));
        Assert.All(party.Members, member => Assert.Equal(0, member.Npc));
    }

    // OVL05.PAS:188-353: the fight is settled when the script goes on. A party that fled keeps only those who ran.
    [Fact]
    public void AFoughtFightIsSettledAndTheScriptGoesOn()
    {
        var party = new Party("ONE", "TWO");
        var machine = WithMonsters();
        machine.Memory.Party = party;
        machine.Load(Block([11, .. Byte(5), .. Byte(1), .. Byte(9), 36, 0x00]));
        using var run = machine.Run(PoolScriptEntry.Step).GetEnumerator();
        Assert.True(run.MoveNext());
        var battle = Assert.IsType<BattleEvent>(run.Current);
        party.Members[0].Status = CreatureStatus.Dead;
        party.Members[1].Status = CreatureStatus.Running;
        battle.Fought = true;

        Assert.True(run.MoveNext());

        var found = Assert.IsType<TreasureFoundEvent>(run.Current);
        Assert.True(found.Battle!.Fled);
        Assert.Equal("TWO", Assert.Single(party.Members).Name);
        Assert.Equal(0x81, machine.Memory[0x6DC7]);
        Assert.False(run.MoveNext());
    }

    // OVL10.PAS:978: word 819 is cleared as a fight starts.
    [Fact]
    public void AFightStartsWithNoAllyAttacked()
    {
        var machine = WithMonsters();
        machine.Memory.Party = new Party("ONE");
        machine.Load(Block([.. Save(1, 0x6E33), 11, .. Byte(5), .. Byte(1), .. Byte(9), 36, 0x00]));
        using var run = machine.Run(PoolScriptEntry.Step).GetEnumerator();

        Assert.True(run.MoveNext());

        Assert.IsType<BattleEvent>(run.Current);
        Assert.Equal(0, machine.Memory[0x6E33]);
    }

    // OVL03.PAS:2036-2038: redrawing the area takes the event byte of the party's square.
    [Fact]
    public void RedrawingTheAreaTakesTheSquaresEventByte()
    {
        var machine = new PoolScriptMachine(new Highest()) { EventAt = (column, row) => (byte)(column + (row * 16)) };
        machine.Load(Block([.. Save(3, 0xC04B), .. Save(2, 0xC04C), 45, .. Word(0x2C90), 0x00]));

        _ = machine.Run(PoolScriptEntry.Step).ToArray();

        Assert.Equal(35, machine.Memory[0xC04F]);
    }

    // OVL07.PAS:926-990 and OVL05.PAS:DuelMode: word $8000 pits the selected member alone against a copy called ROLF;
    // winning is worth 100 for each of their highest level, to them only.
    [Fact]
    public void ADuelIsFoughtAgainstACopyAndPaysTheDuelist()
    {
        var party = new Party("ONE", "TWO") { Selected = 1 };
        party.Members[1].HighestLevel = 3;
        var machine = WithMonsters();
        machine.Memory.Party = party;
        machine.Load(Block([45, .. Word(0x8000), 36, 0x00]));
        using var run = machine.Run(PoolScriptEntry.Step).GetEnumerator();
        Assert.True(run.MoveNext());
        var battle = Assert.IsType<BattleEvent>(run.Current);
        Assert.True(battle.Duel);
        Assert.Same(party.Members[1], Assert.Single(battle.Party));
        var copy = Assert.Single(Assert.Single(battle.Groups).Members);
        Assert.Equal(("ROLF", 1, 0xB2), (copy.Name, (int)copy.Side, (int)copy.Npc));
        battle.Fought = true;

        Assert.True(run.MoveNext());

        var found = Assert.IsType<TreasureFoundEvent>(run.Current);
        Assert.Equal((true, 300L), (found.Battle!.DuelWon!.Value, found.Battle.Experience));
        Assert.Equal((0, 300), ((int)party.Members[0].Experience, (int)party.Members[1].Experience));
        Assert.Equal(2, party.Members.Count);
    }

    // OVL05.PAS:564-585: a member who ends a fight on the monsters' side leaves the party, and word 819 (OVL13.PAS:1575)
    // tells the script of the attack.
    [Fact]
    public void AMemberWhoTurnedOnThePartyLeavesItAfterTheFight()
    {
        var party = new Party("ONE", "TWO");
        var machine = WithMonsters();
        machine.Memory.Party = party;
        machine.Load(Block([11, .. Byte(5), .. Byte(1), .. Byte(9), 36, 0x00]));
        using var run = machine.Run(PoolScriptEntry.Step).GetEnumerator();
        Assert.True(run.MoveNext());
        var battle = Assert.IsType<BattleEvent>(run.Current);
        party.Members[1].Side = 1;
        battle.AllyAttacked = true;
        battle.Fought = true;

        Assert.True(run.MoveNext());

        Assert.Equal("ONE", Assert.Single(party.Members).Name);
        Assert.Equal(1, machine.Memory[0x6E33]);
    }

    // OVL07.PAS:400-410 and 470-495: word $10C is the side and the quick fight flag, which is saved.
    [Fact]
    public void AScriptReadsAndSetsTheQuickFightFlag()
    {
        var party = new Party("ONE");
        var machine = WithMonsters();
        machine.Memory.Party = party;

        machine.Memory[0x6C0C] = 0x80;
        Assert.True(party.Members[0].QuickFight);
        Assert.Equal(0x80, machine.Memory[0x6C0C]);
        party.Members[0].Race = Race.Human;
        var saved = PoolCharacterFiles.Decode(PoolCharacterFiles.Encode(party.Members[0]));
        Assert.True(saved.QuickFight);
        machine.Memory[0x6C0C] = 0;
        Assert.False(party.Members[0].QuickFight);
    }

    // OVL03.PAS:1204-1232: with monsters added, command 36 is a fight. A host that cannot fight it stops the script.
    [Fact]
    public void AFightNotFoughtStopsTheScript()
    {
        var machine = WithMonsters();
        machine.Load(Block([11, .. Byte(5), .. Byte(1), .. Byte(9), 36, 0x00]));

        using var run = machine.Run(PoolScriptEntry.Step).GetEnumerator();

        Assert.True(run.MoveNext());
        var battle = Assert.IsType<BattleEvent>(run.Current);
        Assert.Equal(9, Assert.Single(battle.Groups).Picture);
        Assert.Empty(machine.EncounterMonsters);
        Assert.Throws<NotSupportedException>(() => run.MoveNext());
    }

    // OVL03.PAS:EngineActionCommand: the word less $7FFF picks the action, and any other word does nothing. $BA03 is the
    // sound, which the port does not play yet.
    [Theory]
    [InlineData(0x0806)]
    [InlineData(0xC01B)]
    [InlineData(0xBA03)]
    public void AnEngineWordWithNothingToShowGoesOn(int word)
    {
        var machine = new PoolScriptMachine(new Highest());
        machine.Load(Block([45, .. At((ushort)word), 58, 0x00]));

        Assert.IsType<PauseEvent>(Assert.Single(machine.Run(PoolScriptEntry.Step).ToArray()));
    }

    // OVL03.PAS:1689-1710: the value of the attitude chosen.
    [Fact]
    public void AnAttitudeStoresItsValue()
    {
        var machine = new PoolScriptMachine(new Highest());
        machine.Load(Block([44, .. Byte(10), .. Byte(11), .. Byte(12), .. Byte(13), .. Byte(14), .. At(Out), 0x00]));

        foreach (var item in machine.Run(PoolScriptEntry.Step))
        {
            var menu = Assert.IsType<MenuEvent>(item);
            Assert.Equal(["HAUGHTY", "SLY", "NICE", "MEEK", "ABUSIVE"], menu.Options);
            menu.Choice = 3;
        }

        Assert.Equal(13, machine.Memory[Out]);
    }

    // OVL03.PAS:1531-1665: with reaction 1 two advances bring the monsters to the party, where PARLAY takes ADVANCE's
    // place and gives result 3.
    [Fact]
    public void AnEncounterClosesInUntilTheParley()
    {
        var machine = Encounter(1, new Party("Alia"));
        var shown = new List<string>();

        foreach (var item in machine.Run(PoolScriptEntry.Step))
        {
            switch (item)
            {
                case MonsterEvent monster:
                    shown.Add($"at {monster.Distance}");
                    break;
                case MenuEvent menu:
                    shown.Add(menu.Options[3]);
                    menu.Choice = 3;
                    break;
            }
        }

        Assert.Equal(["at 2", "ADVANCE", "at 1", "ADVANCE", "at 0", "PARLAY"], shown);
        Assert.Equal(3, machine.Memory[Out]);
    }

    // OVL03.PAS:1568-1574 and OVL07.PAS:MovementRange: reaction 0 lets the party flee when its slowest member is fast
    // enough. Haste and slow count for the first member too (user, 2026-12-29).
    [Theory]
    [InlineData(12, null, 2)]
    [InlineData(11, null, 1)]
    [InlineData(6, 0x27, 2)]
    [InlineData(23, 0x2A, 1)]
    public void FleeingNeedsTheSlowestMemberToBeFastEnough(byte movement, int? effect, int result)
    {
        var party = new Party("Alia");
        party.Members[0].Combat.Movement = movement;
        if (effect is { } id)
        {
            party.Members[0].Effects.Add(new((byte)id, 1, 0, 0));
        }
        var machine = Encounter(0, party);

        foreach (var item in machine.Run(PoolScriptEntry.Step))
        {
            if (item is MenuEvent menu)
            {
                menu.Choice = 2;
            }
        }

        Assert.Equal(result, machine.Memory[Out]);
    }

    // Command 41 with one reaction for all five choices, no lines, and movement 12 to flee.
    private static PoolScriptMachine Encounter(byte reaction, IPoolScriptParty party)
    {
        const int Line = 0x4C50;
        var machine = new PoolScriptMachine(new Highest());
        machine.Memory.Party = party;
        machine.Load(Block(
        [
            41, .. Byte(1), .. Byte(2), .. Byte(3), .. At(Out),
            .. Byte(reaction), .. Byte(reaction), .. Byte(reaction), .. Byte(reaction), .. Byte(reaction),
            .. StringAt(Line), .. StringAt(Line), .. StringAt(Line), .. Byte(12), .. Byte(12),
            0x00,
        ]));
        return machine;
    }

    private static PoolScriptMachine Run(byte[] code, IPoolScriptParty party)
    {
        var machine = new PoolScriptMachine(new Highest());
        machine.Memory.Party = party;
        machine.Load(Block(code));
        _ = machine.Run(PoolScriptEntry.Step).ToArray();
        return machine;
    }

    private sealed class Party(params string[] names) : IPoolScriptParty
    {
        private readonly List<PoolCharacter> members = [.. names.Select(name => new PoolCharacter { Name = name })];

        public IReadOnlyList<PoolCharacter> Members => members;

        public int Selected { get; set; }

        public int Changed { get; private set; }

        public void RemoveSelected()
        {
            members.RemoveAt(Selected);
            Selected = Math.Max(0, Selected - 1);
        }

        public int Passed { get; private set; }

        public IReadOnlyList<long> PassMinutes(int minutes)
        {
            Passed += minutes;
            return [0, minutes, 0, 0, 0, 0, 0];
        }

        public void ItemsChanged(PoolCharacter member) => Changed++;

        public void Join(PoolCharacter member)
        {
            members.Add(member);
            Selected = members.Count - 1;
        }
    }

    // OVL03.PAS:1950-1969: the monster joins and is selected, computer-run with half the second number as its morale.
    // Word $6E3E counts the party (OVL17.PAS:580).
    [Fact]
    public void AComputerMemberJoins()
    {
        var party = new Party("ONE");
        var machine = new PoolScriptMachine(new Highest())
        {
            Monsters = (tileSet, number) => number == 0x6B
                ? new PoolCharacter { Name = "DIRTEN", Race = Race.Human }
                : null,
        };
        machine.Memory.Party = party;
        machine.Load(Block([54, .. Byte(0x6B), .. Byte(0x63), 0x00]));

        var raised = machine.Run(PoolScriptEntry.Step).ToArray();

        Assert.IsType<PartyChangedEvent>(Assert.Single(raised));
        Assert.Equal((2, 1, "DIRTEN", 0xB1), (party.Members.Count, party.Selected, party.Members[1].Name, party.Members[1].Npc));
        Assert.Equal(2, machine.Memory[0x6E3E]);
    }

    // SOURCE DEFECT: OVL03.PAS:1958-1962.
    [Fact]
    public void AFullPartyTakesNobodyAndTheSelectedMemberBecomesComputerRun()
    {
        var party = new Party("1", "2", "3", "4", "5", "6", "7", "8");
        var machine = new PoolScriptMachine(new Highest());
        machine.Memory.Party = party;
        machine.Load(Block([54, .. Byte(1), .. Byte(0x64), 0x00]));

        _ = machine.Run(PoolScriptEntry.Step).ToArray();

        Assert.Equal((8, 0xB2), (party.Members.Count, party.Members[0].Npc));
    }

    private static ScriptEvent[] Events(byte[] code)
    {
        var machine = new PoolScriptMachine(new Highest());
        machine.Load(Block(code));
        return machine.Run(PoolScriptEntry.Step).ToArray();
    }

    private static PoolScriptMachine Run(byte[] code)
    {
        var machine = new PoolScriptMachine(new Highest());
        machine.Load(Block(code));
        _ = machine.Run(PoolScriptEntry.Step).ToArray();
        return machine;
    }

    // A two-byte prefix, five header entries of a filler byte and a word operand, then the code, which every entry runs.
    private static byte[] Block(byte[] code)
    {
        byte[] entry = [0, .. Word(Main)];
        return [0, 0, .. entry, .. entry, .. entry, .. entry, .. entry, .. code];
    }

    private static byte[] Byte(byte value) => [0, value];

    private static byte[] At(int address) => [1, (byte)address, (byte)(address >> 8)];

    private static byte[] Word(int value) => [2, (byte)value, (byte)(value >> 8)];

    private static byte[] StringAt(int address) => [0x81, (byte)address, (byte)(address >> 8)];

    private static byte[] Save(byte value, int address) => [0x09, .. Byte(value), .. At(address)];

    private sealed class Highest : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) => maximumInclusive;
    }
}
