using ModernGoldBox.Scripting;
using ModernGoldBox.Core.Items;
using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ModernGoldBox.Import;
using DeathKnightsOfKrynn.Core.Combat;
using DeathKnightsOfKrynn.Core.Camp;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Formats.Import;
using DeathKnightsOfKrynn.Formats.Scripting;
using ModernGoldBox.Core;
using ModernGoldBox.Formats;

namespace DeathKnightsOfKrynn.Formats.Tests;

public sealed class ScriptMachineTests
{
    private const ushort Scratch = 0x4C40;

    // gameinit.pas:144-146 (InitializeGame: the start-up state faces north, the usual start from the party menu), 252-259 and eclvm.pas:1748-1756, 1791.
    [Fact]
    public void ANewGameRunsScript16FromItsStartingPlace()
    {
        var machine = Machine((16, Main(0x1D, 0x00)));

        var events = machine.StartNewGame().ToArray();

        Assert.IsType<ContinueEvent>(Assert.Single(events));
        Assert.Equal((7, 13, MapFacing.North), (machine.Memory.X, machine.Memory.Y, machine.Memory.Facing));
        Assert.Equal(3, machine.Memory[ScriptMachine.DifficultyAddress]);
        Assert.Equal(16, machine.Memory[ScriptMachine.ScriptIdAddress]);
    }

    // gameinit.pas:246-248 (ResetGameState): every moon starts at phase 2.
    [Fact]
    public void ANewGameStartsEveryMoonAtPhaseTwo()
    {
        var machine = Machine((16, Main(0x1D, 0x00)));

        _ = machine.StartNewGame().ToArray();

        Assert.Equal([2, 2, 2], Enumerable.Range(0, 3).Select(m => (int)machine.Memory[(ushort)(ScriptMachine.MoonPhaseAddress + m)]));
    }

    // eclvm.pas:1102-1113, 615-626.
    [Theory]
    [InlineData(true, "YES")]
    [InlineData(false, "NO")]
    public void TheAnswerDecidesWhichIfRuns(bool yes, string expected)
    {
        var machine = Machine((16, Main([
            0x22,
            0x16, .. Print("YES"),
            0x17, .. Print("NO"),
            0x00])));
        var seen = new List<string>();

        foreach (var item in machine.StartNewGame())
        {
            if (item is YesNoEvent question)
            {
                question.Yes = yes;
            }
            else
            {
                seen.Add(((TextEvent)item).Text);
            }
        }

        Assert.Equal([expected], seen);
    }

    // eclvm.pas:280-300: subtraction takes the first operand from the second.
    [Fact]
    public void ArithmeticSubtractsTheFirstAndKeepsTheRemainder()
    {
        var machine = Machine((16, Main([
            0x05, .. Byte(3), .. Byte(10), .. At(Scratch),
            0x06, .. Byte(17), .. Byte(5), .. At(Scratch + 1),
            0x00])));

        _ = machine.StartNewGame().ToArray();

        Assert.Equal(7, machine.Memory[Scratch]);
        Assert.Equal(3, machine.Memory[Scratch + 1]);
        Assert.Equal(2, machine.Memory[0x7F3F]);
    }

    // eclvm.pas:628-640 and 1698-1727: the next script sees the last one's id
    // and runs its main, before-move and after-move entries.
    [Fact]
    public void ANewScriptRunsItsThreeEntriesAndLoadsItsMap()
    {
        byte[] main =
        [
            0x21, .. Byte(36), .. Byte(127), .. Byte(255),
            0x09, .. Byte(1), .. At(0xC04C),
            0x1D, 0x00,
        ];
        byte[] beforeMove = [.. Print("BEFORE"), 0x00];
        byte[] afterMove = [.. Print("AFTER"), 0x00];
        var machine = Machine(
            (16, Main([0x20, .. Byte(36), 0x1D])),
            (36, Script(beforeMove, afterMove, main)));

        var events = machine.StartNewGame().ToArray();

        Assert.Equal(
            // eclvm.pas:639: NEWECL also forgets the loaded monster art.
            [new MonsterArtForgottenEvent(), new MapLoadedEvent(36), new ContinueEvent(),
                // eclvm.pas:244-245: each entry ends with an EXIT, which sends the text cursor home.
                new TextEvent("BEFORE", true) { CursorHome = true }, new TextEvent("AFTER", true) { CursorHome = true }],
            events);
        Assert.Equal(36, machine.Memory[ScriptMachine.ScriptIdAddress]);
        Assert.Equal(36, machine.Memory[ScriptMachine.GeoMapAddress]);
        Assert.Equal(1, machine.Memory.Y);
    }

    // eclvm.pas:801-844: the chosen option's index goes to the first operand.
    [Fact]
    public void AMenuStoresTheChoice()
    {
        var machine = Machine((16, Main([
            0x2B, .. At(Scratch), .. Byte(2), .. Text("A"), .. Text("B"),
            0x00])));

        foreach (var menu in machine.StartNewGame().Cast<MenuEvent>())
        {
            Assert.Equal(["A", "B"], menu.Options);
            menu.Choice = 1;
        }

        Assert.Equal(1, machine.Memory[Scratch]);
    }

    // eclvm.pas:1370-1372 and eclmenu.pas:839-850: CALL $C01E steps forward,
    // wrapping at the edge.
    [Fact]
    public void TheMoveCallStepsForwardAndWraps()
    {
        var machine = Machine((16, Main([
            0x09, .. Byte(15), .. At(0xC04B),
            0x09, .. Byte(1), .. At(0xC04D),
            0x2D, .. Word(0xC01E),
            0x00])));

        _ = machine.StartNewGame().ToArray();

        Assert.Equal(0, machine.Memory.X);
    }

    [Fact]
    public void ACommandThatIsNotImplementedStopsTheScript() =>
        Assert.Throws<NotSupportedException>(
            () => Machine((16, Main([0x42]))).StartNewGame().ToArray());

    // eclvm.pas:EclLoadFiles, lines 658-682: with both gate bytes set, ids 1 and 3
    // fill slots 0 and 3; 127 and 255 leave a slot unloaded.
    [Fact]
    public void LoadPiecesWithAGateFillsSlotsZeroAndThree()
    {
        var machine = Machine((16, Main([
            0x09, .. Byte(1), .. At(ScriptMachine.TargetGateAAddress),
            0x09, .. Byte(1), .. At(ScriptMachine.TargetGateBAddress),
            0x37, .. Byte(1), .. Byte(127), .. Byte(127),
            0x00])));

        var loaded = Assert.IsType<WallSetsEvent>(Assert.Single(machine.StartNewGame()));

        Assert.Equal([new WallSetLoad(0, 1), new WallSetLoad(3, null)], loaded.Loads);
    }

    // eclvm.pas:673-681: without a gate each id loads into its own slot.
    [Fact]
    public void LoadPiecesWithoutAGateFillsSlotsOneToThree()
    {
        var machine = Machine((16, Main([
            0x37, .. Byte(2), .. Byte(255), .. Byte(5),
            0x00])));

        var loaded = Assert.IsType<WallSetsEvent>(Assert.Single(machine.StartNewGame()));

        Assert.Equal([new WallSetLoad(1, 2), new WallSetLoad(2, null), new WallSetLoad(3, 5)], loaded.Loads);
    }

    // eclvm.pas:1318-1355 (EclSpell): the first enabled member with the spell
    // memorized, the slot it is in, and how many members come before it.
    [Fact]
    public void TheSpellCommandFindsTheFirstMemberWithTheSpell()
    {
        var machine = Machine((16, Main([
            0x3B, .. Byte(3), .. At(Scratch), .. At(Scratch + 1),
            0x00])));
        machine.Party =
        [
            Member(enabled: true, (2, 9, false)),
            Member(enabled: false, (0, 3, false)),
            Member(enabled: true, (5, 9, false), (7, 3, false)),
        ];

        _ = machine.StartNewGame().ToArray();

        Assert.Equal(7, machine.Memory[Scratch]);
        Assert.Equal(2, machine.Memory[Scratch + 1]);
    }

    [Fact]
    public void TheSpellCommandStoresSlotZeroForTheFirstMember()
    {
        var machine = Machine((16, Main([
            0x3B, .. Byte(3), .. At(Scratch), .. At(Scratch + 1),
            0x00])));
        machine.Party = [Member(enabled: true, (0, 3, false)), Member(enabled: true, (1, 3, false))];

        _ = machine.StartNewGame().ToArray();

        Assert.Equal(0, machine.Memory[Scratch]);
        Assert.Equal(0, machine.Memory[Scratch + 1]);
    }

    // eclvm.pas:1337, 1343-1346: a pending spell has bit 7 set, and no match
    // leaves 255 and the member count less one.
    [Fact]
    public void ASpellNotYetMemorizedIsNotFound()
    {
        var machine = Machine((16, Main([
            0x3B, .. Byte(3), .. At(Scratch), .. At(Scratch + 1),
            0x00])));
        machine.Party = [Member(enabled: true, (4, 3, true)), Member(enabled: true), Member(enabled: true)];

        _ = machine.StartNewGame().ToArray();

        Assert.Equal(255, machine.Memory[Scratch]);
        Assert.Equal(2, machine.Memory[Scratch + 1]);
    }

    // eclvm.pas:328-361 (EclLoadCharacter): the argument is a position in the party. The member is current while the script runs;
    // eclvm.pas:230-233 (EclExit) makes the character the script started with current again.
    [Fact]
    public void LoadCharacterMakesTheMemberAtThePositionCurrentUntilTheScriptExits()
    {
        var machine = Machine((16, Main([0x0A, .. Byte(2), 0x1D, 0x00])));
        machine.Party = [Member(true), Member(true), Member(true)];
        var during = -1;

        foreach (var item in machine.StartNewGame())
        {
            during = machine.CurrentIndex;
        }

        Assert.Equal(2, during);
        Assert.False(machine.CharacterNotFound);
        Assert.Equal(0, machine.CurrentIndex);
    }

    [Fact]
    public void LoadCharacterPastTheEndOfThePartyFindsNoOne()
    {
        var machine = Machine((16, Main([0x0A, .. Byte(5), 0x00])));
        machine.Party = [Member(true), Member(true)];

        _ = machine.StartNewGame().ToArray();

        Assert.Equal(0, machine.CurrentIndex);
        Assert.True(machine.CharacterNotFound);
    }

    // eclmenu.pas:416-512 (SpecialReadZ1, SpecialWriteZ1): hit points and the
    // memorized spells of the current character sit at $7C00 + $119 and $7C1B.
    [Fact]
    public void AScriptReadsAndWritesTheCurrentCharacter()
    {
        var machine = Machine((16, Main([
            0x0A, .. Byte(1),
            0x09, .. At(0x7D19), .. At(Scratch),
            0x09, .. Byte(7), .. At(0x7D19),
            0x09, .. Byte(0x83), .. At(0x7C1B + 4),
            0x00])));
        machine.Party = [Member(true), Member(true, (0, 1, false))];
        var hitPoints = machine.Party[1].HitPoints.Current;

        _ = machine.StartNewGame().ToArray();

        Assert.Equal(hitPoints, machine.Memory[Scratch]);
        Assert.Equal(7, machine.Party[1].HitPoints.Current);
        Assert.Contains(machine.Party[1].Spells!.Memorized, m => m.Slot == 4 && m.Spell == 3 && m.Pending);
    }

    // eclvm.pas:1029-1060 (EclTreasure): the three amounts join the pool and
    // the listed items go on the treasure, the newest first.
    [Fact]
    public void TreasureAddsMoneyToThePoolAndItemsToTheList()
    {
        var machine = Machine((16, Main([
            0x27, .. Byte(10), .. Byte(2), .. Byte(0), .. Byte(2), .. Byte(7), .. Byte(9),
            0x27, .. Byte(5), .. Byte(0), .. Byte(1), .. Byte(0),
            0x00])));

        _ = machine.StartNewGame().ToArray();

        Assert.Equal((15, 2, 1), machine.PooledMoney);
        Assert.Equal(new byte[] { 9, 7 }, machine.TreasureItems);
    }

    // eclvm.pas:1445-1451 (EclDump) and chargen.pas:1284-1311: the member
    // before the removed one becomes current.
    [Fact]
    public void DumpRemovesTheCurrentCharacter()
    {
        var machine = Machine((16, Main([0x0A, .. Byte(2), 0x3E, 0x00])));
        machine.Party = [Member(true), Member(true, (0, 1, false)), Member(true)];

        _ = machine.StartNewGame().ToArray();

        Assert.Equal(2, machine.Party.Count);
        Assert.Equal(1, machine.CurrentIndex);
        Assert.Single(machine.Party[1].Spells!.Memorized);
    }

    [Fact]
    public void DumpOfTheFirstMemberMakesTheNextCurrent()
    {
        var machine = Machine((16, Main([0x0A, .. Byte(0), 0x3E, 0x00])));
        machine.Party = [Member(true), Member(true)];

        _ = machine.StartNewGame().ToArray();

        Assert.Single(machine.Party);
        Assert.Equal(0, machine.CurrentIndex);
    }

    // eclvm.pas:547-558: an empty reply is stored as a space.
    [Fact]
    public void InputStringStoresTheReply()
    {
        var machine = Machine((16, Main([0x10, .. Byte(0), .. At(Scratch), 0x00])));

        foreach (var raised in machine.StartNewGame())
        {
            if (raised is InputStringEvent input)
            {
                input.Reply = "HI";
            }
        }

        Assert.Equal("HI", machine.Memory.ReadString(Scratch));
    }

    // eclvm.pas:535-545: INPUT NUMBER stores the typed number at the second operand's address.
    [Fact]
    public void InputNumberStoresTheNumber()
    {
        var machine = Machine((16, Main([0x0F, .. Byte(0), .. At(Scratch), 0x00])));

        foreach (var raised in machine.StartNewGame())
        {
            if (raised is InputNumberEvent input)
            {
                input.Value = 42;
            }
        }

        Assert.Equal(42, machine.Memory[Scratch]);
    }

    [Fact]
    public void JournalEntryAsksTheHostToShowTheEntry()
    {
        var machine = Machine((16, Main([0x1F, .. Byte(12), 0x00])));

        var journal = machine.StartNewGame().OfType<JournalEntryEvent>().Single();

        Assert.Equal("This is recorded as journal entry 12.", journal.Text);
    }

    // eclvm.pas:362-382 (EclSetupMonster) and eclmenu.pas:296-320
    // (MaxMonsterDist): the monster stands as far as the open cells ahead (two
    // at most) or the script's greatest distance, whichever is nearer.
    [Theory]
    [InlineData(5, 2)]
    [InlineData(1, 1)]
    public void SetupMonsterPlacesTheMonsterAtTheNearerDistance(byte greatest, int expected)
    {
        var machine = Machine((16, Main([0x21, .. Byte(36), .. Byte(127), .. Byte(255), 0x0C, .. Byte(7), .. Byte(greatest), .. Byte(9), .. Byte(3), 0x00])));

        var shown = machine.StartNewGame().OfType<MonsterEvent>().Single();

        Assert.Equal(new MonsterEvent(7, 9, (byte)expected), shown);
        Assert.Equal(expected, machine.Memory[0x7EC1]);
        Assert.Equal(greatest, machine.Memory[0x7EC0]);
        Assert.Equal(3, machine.CombatDirectionFlags);
    }

    // eclvm.pas:1393-1401 (EnterCamp) from PROGRAM 9: an interrupted rest runs the camp-interrupted entry, then the script goes on.
    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 7)]
    public void AScriptsCampRunsTheInterruptedEntry(bool interrupted, int expected)
    {
        byte[] main = [0x38, .. Byte(9), 0x00];
        byte[] resting = [0x09, .. Byte(7), .. At(Scratch), 0x00];
        const int start = 0x8000 + 20;
        byte[] Entry(int address) => [0, .. Word(address)];
        byte[] block =
        [
            0, 0,
            // Before move, after move, before camp, camp interrupted, main; the first three only exit.
            .. Entry(start + main.Length + resting.Length), .. Entry(start + main.Length + resting.Length),
            .. Entry(start + main.Length + resting.Length), .. Entry(start + main.Length), .. Entry(start),
            .. main, .. resting, 0x00,
        ];
        var machine = Machine((16, block));

        foreach (var item in machine.StartNewGame())
        {
            if (item is CampEvent)
            {
                machine.ScriptCampInterrupted = interrupted;
            }
        }

        Assert.Equal(expected, machine.Memory[Scratch]);
    }

    // eclvm.pas:1420-1423 (EclProgram): a character chosen by LOAD CHARACTER is put back before the party menu.
    [Fact]
    public void TheScriptsOwnCharacterIsCurrentAgainInThePartyMenu()
    {
        var machine = Machine((16, Main([0x0A, .. Byte(1), 0x38, .. Byte(0), 0x00])));
        machine.Party = [Member(true), Member(true)];
        var during = -1;

        foreach (var item in machine.StartNewGame())
        {
            if (item is CommandEvent { Opcode: 0x38 })
            {
                during = machine.CurrentIndex;
            }
        }

        Assert.Equal(0, during);
    }

    // eclmenu.pas:621-636 (WriteGbvmString) and types.pas:133 (String[15]).
    [Fact]
    public void AStringWrittenAt7C00RenamesTheCurrentCharacter()
    {
        var machine = Machine((16, Main([0x00])));
        machine.Party = [Member(true), Member(true)];
        _ = machine.StartNewGame().ToArray();

        machine.Memory.WriteString(0x7C00, "Sir Karl of Vingaard");

        Assert.Equal("Sir Karl of Vin", machine.CurrentCharacter!.Identity.Name);
    }

    // eclvm.pas:489-500 (EclApproach): one cell nearer each time, none once adjacent.
    [Fact]
    public void ApproachBringsTheMonsterNearerUntilItIsAdjacent()
    {
        var machine = Machine((16, Main([
            0x21, .. Byte(36), .. Byte(127), .. Byte(255),
            0x0C, .. Byte(7), .. Byte(5), .. Byte(9), .. Byte(0),
            0x0D, 0x0D, 0x0D, 0x00])));

        var shown = machine.StartNewGame().OfType<MonsterEvent>().Select(e => e.Distance).ToArray();

        Assert.Equal(new byte[] { 2, 1, 0 }, shown);
    }

    // eclvm.pas:846-863 (EclClearMonsters).
    [Fact]
    public void ClearMonstersEmptiesThePool()
    {
        var machine = Machine((16, Main([
            0x27, .. Byte(10), .. Byte(2), .. Byte(0), .. Byte(1), .. Byte(7),
            0x1C, 0x00])));

        _ = machine.StartNewGame().ToArray();

        Assert.Equal((0, 0, 0), machine.PooledMoney);
        Assert.Empty(machine.TreasureItems);
        Assert.Equal(8, machine.IconAnimation);
    }

    // eclvm.pas:1300-1316 (EclAddNpc) and saveload.pas:632-676: the monster joins as an NPC of half the morale with bit 7 set, in the first
    // free order slot, and becomes the current character.
    [Fact]
    public void AddNpcJoinsTheMonsterAsANonPlayerCharacter()
    {
        var machine = Machine((16, Main([
            0x36, .. Byte(5), .. Byte(100),
            0x36, .. Byte(6), .. Byte(41),
            0x00])));
        machine.MonsterSource = id => Monster(id, side: 0, hitPoints: 40);

        _ = machine.StartNewGame().ToArray();

        Assert.Equal(["M5", "M6"], machine.Party.Select(m => m.Identity.Name));
        Assert.Equal(new byte[] { 0x80 | 50, 0x80 | 20 }, machine.Party.Select(m => m.Identity.Npc));
        Assert.Equal(new byte[] { 5, 6 }, machine.Party.Select(m => m.Identity.CreatureId));
        Assert.Equal(new byte[] { 0, 1 }, machine.Party.Select(m => m.Appearance.PartyOrder));
        Assert.Equal(1, machine.CurrentIndex);
        Assert.Equal(2, machine.Memory[0x7F3E]);
    }

    // eclvm.pas:EclRedrawExit: the window and the view are the screen's to draw, and nothing after the command runs.
    [Fact]
    public void RedrawExitAsksForTheRedrawAndEndsTheScript()
    {
        var machine = Machine((16, Main([0x23, .. Print("NEVER"), 0x00])));

        var events = machine.StartNewGame().ToArray();

        Assert.Single(events.OfType<CommandEvent>(), item => item.Opcode == 0x23);
        Assert.Empty(events.OfType<TextEvent>());
    }

    // eclvm.pas:244-245 (EclExit): the first thing a run asks for after a script ended sends the text cursor home.
    [Fact]
    public void TheFirstTextAfterAnExitStartsAtTheCorner()
    {
        var machine = Machine((16, Main([.. Print("ONE"), .. Print("TWO"), 0x00])));
        _ = machine.StartNewGame().ToArray();

        var again = machine.StartNewGame().OfType<TextEvent>().ToArray();

        Assert.Equal([true, false], again.Select(text => text.CursorHome));
    }

    // eclvm.pas:EclNoOperation (1577-1580): opcode $29 only steps past itself.
    [Fact]
    public void NoOperationDoesNothing()
    {
        var machine = Machine((16, Main([0x29, .. Print("AFTER"), 0x00])));

        var events = machine.StartNewGame().OfType<TextEvent>();

        Assert.Equal("AFTER", Assert.Single(events).Text);
    }

    // DECIDED (user, 2026-12-31): a full party is offered the dismissal of an NPC in place of eclvm.pas:1310-1314 changing a member.
    [Theory]
    [InlineData(2, "M1,M3,M4,M5,M6,M7,M8,M9")]
    [InlineData(0, "M1,M2,M3,M4,M5,M6,M7,M8")]
    public void AddNpcToAFullPartyAsksWhichNpcToDismiss(int choice, string names)
    {
        var machine = Machine((16, Main([
            .. Enumerable.Range(1, 9).SelectMany(n => new byte[] { 0x36, 0, (byte)n, 0, 100 }),
            0x00])));
        machine.MonsterSource = id => Monster(id, side: 0, hitPoints: 40);

        foreach (var item in machine.StartNewGame())
        {
            if (item is MenuEvent menu)
            {
                Assert.Equal("Your party is full. Dismiss whom?", menu.Prompt);
                Assert.Equal("No one", menu.Options[0]);
                Assert.Equal(9, menu.Options.Count);
                menu.Choice = choice;
            }
        }

        Assert.Equal(names, string.Join(',', machine.Party.Select(member => member.Identity.Name)));
        Assert.All(machine.Party, member => Assert.Equal(0x80 | 50, member.Identity.Npc));
    }

    [Fact]
    public void AddNpcToAFullPartyWithNoNpcOnlySaysSo()
    {
        var machine = Machine((16, Main([
            .. Enumerable.Range(1, 8).SelectMany(n => new byte[] { 0x36, 0, (byte)n, 0, 100 }),
            0x36, .. Byte(9), .. Byte(100),
            0x00])));
        machine.MonsterSource = id => Monster(id, side: 0, hitPoints: 40);
        var menus = new List<MenuEvent>();

        foreach (var item in machine.StartNewGame())
        {
            // The eight become the player's own characters before the ninth asks.
            if (machine.Party.Count == 8)
            {
                foreach (var member in machine.Party)
                {
                    member.Identity.Npc = 0;
                }
            }
            if (item is MenuEvent menu)
            {
                menus.Add(menu);
            }
        }

        Assert.Equal(["Continue"], Assert.Single(menus).Options);
        Assert.Equal(8, machine.Party.Count);
        Assert.All(machine.Party, member => Assert.Equal(0, member.Identity.Npc));
    }

    // eclvm.pas:1748-1771 and 1750-1752: the demo runs script 2 from its main entry, and the party it built is removed at its end.
    [Fact]
    public void TheDemoPlaysScriptTwoAndRemovesItsParty()
    {
        var machine = Machine((2, Main([
            0x36, .. Byte(5), .. Byte(100),
            .. Print("DEMO"),
            0x00])));
        machine.MonsterSource = id => Monster(id, side: 0, hitPoints: 40);

        var events = machine.StartDemo().ToArray();

        Assert.True(machine.DemoMode);
        Assert.Equal(ScriptMachine.DemoScript, machine.ScriptId);
        Assert.Equal("DEMO", Assert.Single(events.OfType<TextEvent>()).Text);
        Assert.Single(events.OfType<CommandEvent>(), item => item.Opcode == 0x36);
        Assert.Empty(machine.Party);
    }

    // eclvm.pas:383-487 (EclLoadMonster): copies share a monster's record and
    // take the next combat icon slot (8 first), and an enemy's hit points follow
    // the difficulty: hit points x (difficulty + 1) div 4.
    [Fact]
    public void LoadMonsterAddsCopiesWithTheNextIconSlot()
    {
        var machine = Machine((16, Main([
            0x0B, .. Byte(5), .. Byte(3), .. Byte(20),
            0x0B, .. Byte(6), .. Byte(1), .. Byte(21),
            0x00])));
        machine.MonsterSource = id => Monster(id, side: 1, hitPoints: 40);

        _ = machine.StartNewGame().ToArray();

        Assert.Equal(4, machine.LoadedMonsterCount);
        Assert.Equal(["M5", "M5", "M5", "M6"], machine.Monsters.Select(m => m.Identity.Name));
        Assert.Equal(new byte[] { 8, 8, 8, 9 }, machine.Monsters.Select(m => m.Appearance.PartyOrder));
        Assert.Equal(20, machine.CombatIcons[8]);
        Assert.Equal(21, machine.CombatIcons[9]);
        Assert.Equal(10, machine.IconAnimation);
    }

    [Theory]
    [InlineData(5, 1, 60)]    // 40 x 6 div 4
    [InlineData(1, 1, 20)]    // 40 x 2 div 4
    [InlineData(0, 1, 40)]    // no scaling
    [InlineData(6, 1, 40)]    // none above 5
    [InlineData(5, 0, 40)]    // a friend is not scaled
    public void LoadMonsterScalesAnEnemysHitPointsByTheDifficulty(byte difficulty, sbyte side, int expected)
    {
        var machine = Machine((16, Main([
            0x09, .. Byte(difficulty), .. At(ScriptMachine.DifficultyAddress),
            0x0B, .. Byte(5), .. Byte(1), .. Byte(20),
            0x00])));
        machine.MonsterSource = id => Monster(id, side: side, hitPoints: 40);

        _ = machine.StartNewGame().ToArray();

        Assert.Equal(expected, machine.Monsters[0].HitPoints.Current);
        Assert.Equal(expected, machine.Monsters[0].HitPoints.Maximum);
    }

    [Fact]
    public void LoadMonsterNeverLeavesAMonsterWithNoHitPoints()
    {
        var machine = Machine((16, Main([
            0x09, .. Byte(1), .. At(ScriptMachine.DifficultyAddress),
            0x0B, .. Byte(5), .. Byte(1), .. Byte(20),
            0x00])));
        machine.MonsterSource = id => Monster(id, side: 1, hitPoints: 1);

        _ = machine.StartNewGame().ToArray();

        Assert.Equal(1, machine.Monsters[0].HitPoints.Current);
        Assert.Equal(1, machine.Monsters[0].HitPoints.Maximum);
    }

    [Fact]
    public void LoadMonsterStopsAtSixtyThreeMonstersAndCountsTheUndead()
    {
        var machine = Machine((16, Main([
            0x0B, .. Byte(5), .. Byte(40), .. Byte(20),
            0x0B, .. Byte(5), .. Byte(40), .. Byte(20),
            0x0B, .. Byte(5), .. Byte(1), .. Byte(20),
            0x00])));
        machine.MonsterSource = id => Monster(id, side: 1, hitPoints: 10).With(_w => {
            _w.Combat = Monster(id, side: 1, hitPoints: 10).Combat.With(_w => { _w.LevelUndead = 3; });
         });

        _ = machine.StartNewGame().ToArray();

        Assert.Equal(63, machine.LoadedMonsterCount);
        Assert.Equal(63, machine.Monsters.Count);
        // The count of undead is of the monsters read, not of their copies (eclvm.pas:417).
        Assert.Equal(2, machine.UndeadCount);
    }

    [Fact]
    public void ClearMonstersZeroesTheCountAndKeepsTheCreatures()
    {
        var machine = Machine((16, Main([0x0B, .. Byte(5), .. Byte(2), .. Byte(20), 0x1C, 0x00])));
        machine.MonsterSource = id => Monster(id, side: 1, hitPoints: 10);

        _ = machine.StartNewGame().ToArray();

        // eclvm.pas:852-854 zeroes the counts and frees no creature.
        Assert.Equal(2, machine.Monsters.Count);
        Assert.Equal(0, machine.LoadedMonsterCount);
    }

    // eclvm.pas:1155-1246 (EclDamage) and eclmenu.pas:900-925. $E0: every
    // member (bit $40), with a save (bit $80) that the $20 bit waives. No dice,
    // a bonus of 5.
    [Fact]
    public void DamageHurtsEveryMemberWhenTheSaveIsWaived()
    {
        var machine = Machine((16, Main([0x2E, .. Byte(0xE0), .. Byte(0), .. Byte(6), .. Byte(5), .. Byte(0), 0x00])));
        machine.Party = [Member(true), Member(true)];
        var before = machine.Party.Select(m => m.HitPoints.Current).ToArray();

        var events = machine.StartNewGame().ToArray();

        Assert.Equal(before.Select(h => (byte)(h - 5)), machine.Party.Select(m => m.HitPoints.Current));
        Assert.Equal(2, events.OfType<TextEvent>().Count(t => t.Text.EndsWith("is hit FOR 5 points of Damage.")));
        Assert.IsType<ContinueEvent>(events[^1]);
        Assert.False(machine.PartyDefeated);
    }

    // eclmenu.pas:920-924: each line is printed, the damage taken and the party drawn again.
    [Fact]
    public void DamageRedrawsThePartyAfterEachHit()
    {
        var machine = Machine((16, Main([0x2E, .. Byte(0xE0), .. Byte(0), .. Byte(6), .. Byte(5), .. Byte(0), 0x00])));
        machine.Party = [Member(true), Member(true)];
        var before = machine.Party.Select(m => m.HitPoints.Current).ToArray();

        var events = machine.StartNewGame().Where(e => e is TextEvent { Damage: true } or PartyRedrawEvent).ToArray();

        Assert.Equal(4, events.Length);
        Assert.IsType<TextEvent>(events[0]);
        var first = Assert.IsType<PartyRedrawEvent>(events[1]);
        Assert.Equal([(byte)(before[0] - 5), before[1]], first.Party.Select(m => m.HitPoints.Current));
        var second = Assert.IsType<PartyRedrawEvent>(events[3]);
        Assert.Equal(before.Select(h => (byte)(h - 5)), second.Party.Select(m => m.HitPoints.Current));
    }

    // Bit $10: a made save halves the damage, where it cancels it with the bit clear.
    [Theory]
    [InlineData(0xD0, 6)]    // saved, half of 12
    [InlineData(0xC0, 0)]    // saved, nothing
    public void ASaveHalvesOrCancelsTheDamage(byte attack, int expectedLoss)
    {
        var machine = Machine(
            new CombatRollsTests.Scripted([20]),
            (16, Main([0x2E, .. Byte(attack), .. Byte(0), .. Byte(6), .. Byte(12), .. Byte(0), 0x00])));
        machine.Party = [Member(true)];
        var before = machine.Party[0].HitPoints.Current;

        _ = machine.StartNewGame().ToArray();

        Assert.Equal(before - expectedLoss, machine.Party[0].HitPoints.Current);
    }

    // fxengine.pas:594-596: the defender's attack-roll effects change the roll; Invisible (25) takes 4 from it.
    [Theory]
    [InlineData(false, 4)]
    [InlineData(true, 0)]
    public void ADefendersEffectChangesAScriptsAttackRoll(bool invisible, int expectedLoss)
    {
        var machine = Machine(
            new CombatRollsTests.Scripted([1, 7]),
            // One attack of 4 damage, with 6 to add to the roll (the last operand).
            (16, Main([0x2E, .. Byte(1), .. Byte(0), .. Byte(6), .. Byte(4), .. Byte(6), 0x00])));
        var member = Member(true);
        member.Combat.FrontArmorClass = 50;
        if (invisible)
        {
            member.Effects = [new Effect(25, 5, 0, 0)];
        }

        machine.Party = [member];
        var before = member.HitPoints.Current;

        _ = machine.StartNewGame().ToArray();

        Assert.Equal(before - expectedLoss, machine.Party[0].HitPoints.Current);
    }

    // Bit $80 clear: `attack` is a number of separate attacks, each rolled to hit.
    [Fact]
    public void DamageWithoutASaveMakesSeparateAttacks()
    {
        // A natural 20 always hits (it counts as 100). Three attacks of 4.
        var machine = Machine(
            new CombatRollsTests.Scripted([1, 20]),
            (16, Main([0x2E, .. Byte(3), .. Byte(0), .. Byte(6), .. Byte(4), .. Byte(0), 0x00])));
        machine.Party = [Member(true)];
        var before = machine.Party[0].HitPoints.Current;

        _ = machine.StartNewGame().ToArray();

        Assert.Equal(before - 12, machine.Party[0].HitPoints.Current);
    }

    [Fact]
    public void DamageThatLeavesNoOneInPlayEndsTheParty()
    {
        var machine = Machine((16, Main([0x2E, .. Byte(0xE0), .. Byte(0), .. Byte(6), .. Byte(200), .. Byte(0), 0x00])));
        machine.Party = [Member(true), Member(true)];

        var events = machine.StartNewGame().ToArray();

        Assert.True(machine.PartyDefeated);
        Assert.All(machine.Party, m => Assert.Equal(CreatureStatus.Dead, m.Status));
        Assert.Equal(new PartyDestroyedEvent(InCombat: false), events[^1]);
    }

    // eclvm.pas:955-1001 (EclCombat): with no monsters the zone's flags pick the
    // vault ($4D00), the shop ($7F6C) or the temple ($7EE2), in that order, and
    // the flag is cleared; with none set the encounter is settled.
    [Theory]
    [InlineData(0x4D00, typeof(VaultEvent))]
    [InlineData(0x7F6C, typeof(ShopEvent))]
    [InlineData(0x7EE2, typeof(TempleEvent))]
    [InlineData(0x4C40, typeof(PostCombatEvent))]
    public void CombatWithNoMonstersOpensTheServiceTheZoneAsksFor(int flag, Type expected)
    {
        var machine = Machine((16, Main([0x09, .. Byte(1), .. At(flag), 0x24, 0x00])));

        var events = machine.StartNewGame().ToArray();

        Assert.Single(events, e => e.GetType() == expected);
        Assert.DoesNotContain(events, e => e is CombatEvent);
        Assert.Equal(flag == 0x4C40 ? 1 : 0, machine.Memory[(ushort)flag]);
    }

    // postcbt.pas:540-546 (DKK): every member is recalculated after a fight or a settle step; a stale encumbrance shows it.
    // eclvm.pas:992.
    [Fact]
    public void CombatForgetsTheLoadedMonsterArt()
    {
        var machine = Machine((16, Main([0x24, 0x00])));
        machine.BaseItems = new ModernGoldBox.Core.Items.BaseItemTable([]);
        machine.Party = [Member(true)];

        var events = machine.StartNewGame().ToArray();

        Assert.IsType<MonsterArtForgottenEvent>(events[0]);
    }

    [Fact]
    public void ThePartyIsRecalculatedAfterTheSettleStep()
    {
        var machine = Machine((16, Main([0x24, 0x00])));
        machine.BaseItems = new ModernGoldBox.Core.Items.BaseItemTable([]);
        machine.Party = [Member(true)];
        machine.Party[0].Encumbrance = 999;

        _ = machine.StartNewGame().ToArray();

        Assert.NotEqual(999, machine.Party[0].Encumbrance);
    }

    private static ModernGoldBox.Core.Items.Item?[] Templates()
    {
        var templates = new ModernGoldBox.Core.Items.Item?[128];
        for (var id = 1; id < templates.Length; id++)
        {
            templates[id] = new ModernGoldBox.Core.Items.Item("", 1, [0, 0, (byte)id], 0, 0, false, 0xFF, false, 1, 0, (ushort)id, 0, 0, 0, null);
        }
        templates[3] = null; // type 255: no item
        return templates;
    }

    // eclvm.pas:1582-1620 (EclShop): the stock list (here 4: templates 3 and 29) replaces the treasure; a template of type 255 is skipped,
    // the newest is first, the unidentified bits are cleared and the shop opens.
    [Fact]
    public void TheShopCommandStocksAListAndOpens()
    {
        var machine = Machine((16, Main([0x3C, .. Byte(4), 0x00])));
        machine.ItemTemplates = Templates();

        var shop = Assert.Single(machine.StartNewGame().ToArray().OfType<ShopEvent>());

        Assert.Equal([(ushort)29], shop.Stock!.Select(item => item.Value));
        Assert.Equal(0xF8, shop.Stock![0].UnidentifiedMask);
        Assert.Equal(new byte[] { 29 }, machine.TreasureItems);
    }

    // eclvm.pas:1590-1591: a list number outside 1 to 8 is list 1.
    [Fact]
    public void AnUnknownStockListIsListOne()
    {
        Assert.Equal(ShopRules.StockIds(1), ShopRules.StockIds(0));
        Assert.Equal(ShopRules.StockIds(1), ShopRules.StockIds(9));
        Assert.Equal(15, ShopRules.StockIds(1).Count());
    }

    // gdconsts.pas:16-26: list 8 runs 30 entries from position 40 of 56, so only 17 can be read.
    [Fact]
    public void StockListEightEndsWithTheTable()
    {
        Assert.Equal(17, ShopRules.StockIds(8).Count());
        Assert.Equal(62, ShopRules.StockIds(8).Last());
    }

    // gameinit.pas:27-52: templates of 17 bytes from index 1; type 255 is none.
    [Fact]
    public void ItemTemplatesAreReadFromIndexOne()
    {
        var entry = new byte[34];
        entry[0] = 5;      // type
        entry[3] = 9;      // nameIds[3]
        entry[17] = 255;   // the second template is none
        var templates = DeathKnightsOfKrynn.Formats.Items.ItemTemplateReader.Read(entry);
        Assert.Equal(5, templates[1]!.Type);
        Assert.Equal(9, templates[1]!.NameIds[2]);
        Assert.Null(templates[2]);
        Assert.Null(templates[3]);
    }

    [Fact]
    public void TheVaultComesBeforeTheShop()
    {
        var machine = Machine((16, Main([
            0x09, .. Byte(1), .. At(0x4D00),
            0x09, .. Byte(1), .. At(0x7F6C),
            0x24, 0x00])));

        var events = machine.StartNewGame().ToArray();

        Assert.Single(events.OfType<VaultEvent>());
        Assert.Empty(events.OfType<ShopEvent>());
        Assert.Equal(1, machine.Memory[0x7F6C]);
    }

    // postcbt.pas:520-575: the settle step ends by clearing the fight's modifiers.
    [Fact]
    public void SettlingAnEncounterClearsTheFightsModifiers()
    {
        var machine = Machine((16, Main([
            0x09, .. Byte(5), .. At(0x7F70),
            0x09, .. Byte(5), .. At(0x7F71),
            0x09, .. Byte(1), .. At(0x7EE3),
            0x09, .. Byte(1), .. At(0x7EE6),
            0x09, .. Byte(1), .. At(0x4CF5),
            0x09, .. Byte(7), .. At(0x7EC7),
            0x24, 0x00])));

        _ = machine.StartNewGame().ToArray();

        foreach (var address in new ushort[] { 0x7F70, 0x7F71, 0x7EE3, 0x7EE6, 0x4CF5, 0x7EC7 })
        {
            Assert.Equal(0, machine.Memory[address]);
        }
    }

    [Fact]
    public void CombatWithMonstersRunsTheFightThenSettlesIt()
    {
        var machine = Machine((16, Main([
            0x0B, .. Byte(5), .. Byte(3), .. Byte(20),
            0x24,
            0x00])));
        machine.MonsterSource = id => Monster(id, side: 1, hitPoints: 10);

        var events = machine.StartNewGame().ToArray();

        var order = events.Where(e => e is CombatEvent or PostCombatEvent).Select(e => e.GetType()).ToArray();
        Assert.Equal([typeof(CombatEvent), typeof(PostCombatEvent)], order);
        Assert.Equal(3, events.OfType<CombatEvent>().Single().Monsters.Count);
        // postcbt.pas:486-518: the monsters leave, and the count down goes to $7EC8.
        Assert.Empty(machine.Monsters);
        Assert.Equal(3, machine.Memory[0x7EC8]);
        Assert.Equal(1, machine.Memory[0x4CF8]);
        Assert.Equal(0, machine.CombatResult);
        // The source forgets the monsters only on CLEAR MONSTERS (eclvm.pas:854).
        Assert.True(machine.MonstersLoaded);
    }

    // postcbt.pas:43-95 and 103-129 through PostCombat: the pooled steel is worth 2 experience each, shared among the party in play;
    // the summary says the party won.
    [Fact]
    public void AWonFightSharesExperienceForThePooledMoney()
    {
        var machine = Machine((16, Main([
            0x27, .. Byte(100), .. Byte(0), .. Byte(0), .. Byte(0),
            0x0B, .. Byte(5), .. Byte(1), .. Byte(20),
            0x24,
            0x00])));
        machine.MonsterSource = id => Monster(id, side: 1, hitPoints: 10);
        machine.Party = [Member(true), Member(true)];
        var before = machine.Party[0].Progression.Experience;

        var settled = machine.StartNewGame().OfType<PostCombatEvent>().Single();

        Assert.Equal(PostCombatOutcome.Won, settled.Outcome);
        Assert.True(settled.ExperienceShare >= 100);
        Assert.True(machine.Party[0].Progression.Experience >= before + 100);
        // The monsters' own steel joins the pool (postcbt.pas:60-61).
        Assert.True(machine.PooledMoney.Steel >= 100);
    }

    [Fact]
    public void TheFightStartsWithEveryoneOnTheArena()
    {
        var machine = Machine((16, Main([
            0x09, .. Byte(0), .. At(ScriptMachine.InDungeonAddress),
            0x0B, .. Byte(5), .. Byte(3), .. Byte(20),
            0x24,
            0x00])));
        machine.MonsterSource = id => Monster(id, side: 1, hitPoints: 10);

        var start = machine.StartNewGame().OfType<CombatEvent>().Single().Start;

        // The overland ground has room for everyone (combatst.pas:CombatStart, 821-865).
        Assert.NotNull(start);
        Assert.True(start.InCombat);
        Assert.Equal(0, start.RoundNumber);
        Assert.Equal(machine.Party.Count + 3, start.Combatants.Count);
        Assert.All(start.Combatants, c => Assert.True(c.Placed));
    }

    // combat.pas:CombatMain with the real services (FightServices): with no ITEMS table nobody can attack, so the fight runs to the round limit
    // (combat.pas:166, RoundLimit) with the monsters standing.
    [Fact]
    public void AFightRunsToTheRoundLimitWhenNobodyCanAttack()
    {
        var machine = Machine((16, Main([
            0x09, .. Byte(0), .. At(ScriptMachine.InDungeonAddress),
            0x0B, .. Byte(5), .. Byte(3), .. Byte(20),
            0x24,
            0x00])));
        machine.MonsterSource = id => Monster(id, side: 1, hitPoints: 10);
        machine.Party = [Member(true)];

        var start = machine.StartNewGame().OfType<CombatEvent>().Single().Start;

        Assert.NotNull(start);
        Assert.Equal(start.RoundLimit, start.RoundNumber);
        // postcbt.pas:486-518: the count of monsters put out of the fight; no one was.
        Assert.Equal(0, machine.Memory[0x7EC8]);
        Assert.Equal(0, machine.CombatResult);
        Assert.True(machine.Party[0].Enabled);
    }

    // combat.pas:CombatMain: a host that plays the fight itself sees it pause after each creature's turn; the machine settles it afterwards.
    [Fact]
    public void AHostCanPlayTheFightAStepAtATime()
    {
        var machine = Machine((16, Main([
            0x09, .. Byte(0), .. At(ScriptMachine.InDungeonAddress),
            0x0B, .. Byte(5), .. Byte(3), .. Byte(20),
            0x24,
            0x00])));
        machine.MonsterSource = id => Monster(id, side: 1, hitPoints: 10);
        machine.Party = [Member(true)];
        FightSession? fight = null;
        var stepsBefore = -1;
        var settledBefore = false;

        foreach (var item in machine.StartNewGame())
        {
            if (item is CombatEvent { Fight: { } played })
            {
                fight = played;
                Assert.True(fight.Step());
                Assert.False(fight.Finished);
                Assert.Equal(0, fight.State.RoundNumber);
                stepsBefore = 1;
            }
            if (item is PostCombatEvent)
            {
                settledBefore = fight!.Finished;
            }
        }

        Assert.Equal(1, stepsBefore);
        Assert.True(settledBefore);
        Assert.Equal(fight!.State.RoundLimit, fight.State.RoundNumber);
    }

    // combatst.pas:842 and cbtacts.pas:1395: zone1^.attackedAllies ($7F33) says whether the party attacked one of its own in the fight.
    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 1)]
    public void AFightTellsTheScriptWhetherAnAllyWasAttacked(bool attacked, int expected)
    {
        var machine = Machine((16, Main([
            0x09, .. Byte(0), .. At(ScriptMachine.InDungeonAddress), 0x0B, .. Byte(5), .. Byte(3), .. Byte(20), 0x24, 0x00])));
        machine.MonsterSource = id => Monster(id, side: 1, hitPoints: 10);
        machine.Party = [Member(true)];
        machine.Memory[0x7F33] = 1;

        foreach (var item in machine.StartNewGame())
        {
            if (item is CombatEvent { Fight: { } fight })
            {
                fight.State.AttackedAlly = attacked;
            }
        }

        Assert.Equal(expected, machine.Memory[0x7F33]);
    }

    // For a screen that shows each thing as it happens the fight also stops in the middle of turns, and goes the same way: the party's
    // turns are still the player's, and the monsters' steps and attacks are each a stop.
    [Fact]
    public void AFightShownAsItHappensStopsInsideTurnsAndGoesTheSameWay()
    {
        var plain = PlayAttack(shown: false);
        var paced = PlayAttack(shown: true);

        Assert.Equal(0, plain.Shown);
        Assert.True(paced.Shown > 0);
        Assert.True(paced.Said > 0);
        Assert.Equal(plain.Turns, paced.Turns);
        Assert.Equal(plain.HitPoints, paced.HitPoints);
        Assert.Equal(plain.Rounds, paced.Rounds);
    }

    private static (int Shown, int Said, int Turns, int[] HitPoints, int Rounds) PlayAttack(bool shown)
    {
        var machine = Machine((16, Main([
            0x09, .. Byte(0), .. At(ScriptMachine.InDungeonAddress),
            0x0B, .. Byte(5), .. Byte(2), .. Byte(20),
            0x24,
            0x00])));
        machine.MonsterSource = id => Monster(id, side: 1, hitPoints: 10);
        machine.Party = [Member(true)];
        var control = new Scripted((creature, actions, _) =>
        {
            actions.End(creature);
            return [];
        });
        var (stops, said) = (0, 0);
        FightSession? fight = null;

        foreach (var item in machine.StartNewGame())
        {
            if (item is CombatEvent { Fight: { } played })
            {
                fight = played;
                fight.Manual = control;
                fight.ShowAsItHappens = shown;
                while (fight.Step())
                {
                    stops += fight.Showing ? 1 : 0;
                    said += fight.TakeCues().Count;
                }
            }
        }

        return (stops, said, control.Turns.Count, [.. fight!.Creatures.Select(c => (int)c.Character.HitPoints.Current)], fight.State.RoundNumber);
    }

    // The character sheet works on the party's own list: the fight writes its members into it and takes them back.
    [Fact]
    public void TheFightCanHandItsPartyMembersToTheSheetAndTakeThemBack()
    {
        var machine = Machine((16, Main([
            0x09, .. Byte(0), .. At(ScriptMachine.InDungeonAddress),
            0x0B, .. Byte(5), .. Byte(3), .. Byte(20),
            0x24,
            0x00])));
        machine.MonsterSource = id => Monster(id, side: 1, hitPoints: 10);
        machine.Party = [Member(true)];
        var checkedIt = false;

        foreach (var item in machine.StartNewGame())
        {
            if (item is CombatEvent { Fight: { } fight } && !checkedIt)
            {
                var member = fight.Creatures[0];
                Assert.Equal(0, fight.PartyIndexOf(member));
                Assert.Equal(-1, fight.PartyIndexOf(fight.Creatures[^1]));
                member.Character = member.Character.With(_w => { _w.Money = member.Character.Money.With(_w => { _w.Steel = 77; }); });
                fight.PushParty();
                Assert.Equal(77, machine.Party[0].Money.Steel);
                machine.ReplaceMember(0, machine.Party[0].With(_w => { _w.Money = machine.Party[0].Money.With(_w => { _w.Steel = 5; }); }));
                fight.PullParty();
                Assert.Equal(5, member.Character.Money.Steel);
                checkedIt = true;
            }
        }

        Assert.True(checkedIt);
    }

    // cbtacts.pas:2179-2246: as a fight starts an NPC of the party goes on quick-fight, and a conscious knight (order 3, Charisma 25 here, so
    // always under d100) leads it back to the player's control and is announced; an NPC with no knight to lead it stays the computer's.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AKnightLeadsAnNpcBackToThePlayer(bool withKnight)
    {
        var machine = Machine((16, Main([
            0x09, .. Byte(0), .. At(ScriptMachine.InDungeonAddress),
            0x0B, .. Byte(5), .. Byte(3), .. Byte(20),
            0x24,
            0x00])));
        machine.MonsterSource = id => Monster(id, side: 1, hitPoints: 10);
        var knight = Member(true);
        knight = knight.With(_w => {
            _w.Identity = knight.Identity.With(_w => { _w.Npc = 0; _w.KnightOrder = 3; });
            _w.Progression = knight.Progression.With(_w => { _w.ClassLevels = [0, 0, 0, 0, 0, 0, 0, 1]; });
            _w.Status = CreatureStatus.Okay;
            _w.Abilities = [.. knight.Abilities.Select((score, index) => index == 5 ? new AbilityScore(25, 25) : score)];
         });
        var npc = Member(true);
        npc = npc.With(_w => {
            _w.Identity = npc.Identity.With(_w => { _w.Npc = 130; });
            _w.Status = CreatureStatus.Okay;
            _w.Abilities = [.. npc.Abilities.Select((score, index) => index == 1 ? new AbilityScore(12, 12) : score)];
         });
        machine.Party = withKnight ? [knight, npc] : [Member(true), npc];
        FightSession? fight = null;

        foreach (var item in machine.StartNewGame())
        {
            if (item is CombatEvent { Fight: { } played })
            {
                fight = played;
                break;
            }
        }

        var led = fight!.Creatures[1];
        Assert.Equal(withKnight ? 0 : 1, led.Character.Combat.QuickFight);
        Assert.Equal(withKnight ? 1 : 0, fight.Leadership.Count);
        if (withKnight)
        {
            Assert.Same(fight.Creatures[0], fight.Leadership[0].Leader);
            Assert.Same(led, fight.Leadership[0].Led);
        }
    }

    private sealed class Scripted(Func<RoundCreature, ManualActions, int, IEnumerable<bool>> turn) : IManualControl
    {
        public List<RoundCreature> Turns { get; } = [];

        public IEnumerable<bool> Turn(RoundCreature creature, ManualActions actions)
        {
            Turns.Add(creature);
            return turn(creature, actions, Turns.Count);
        }
    }

    // combat.pas:CreatureAction (239-266): a party member who is not quick-fighting is played by the player, a monster by the computer; Delay
    // (combat.pas:375-385) puts the member at the end of the round's order, so it acts a second time in the round.
    [Fact]
    public void APartyMemberPlaysItsOwnTurnAndDelayComesBackLater()
    {
        var machine = Machine((16, Main([
            0x09, .. Byte(0), .. At(ScriptMachine.InDungeonAddress),
            0x0B, .. Byte(5), .. Byte(1), .. Byte(20),
            0x24,
            0x00])));
        machine.MonsterSource = id => Monster(id, side: 1, hitPoints: 10);
        machine.Party = [Member(true)];
        var control = new Scripted((creature, actions, number) =>
        {
            if (number == 1)
            {
                actions.Delay(creature);
            }
            else
            {
                actions.End(creature);
            }
            return [];
        });

        foreach (var item in machine.StartNewGame())
        {
            if (item is CombatEvent { Fight: { } fight })
            {
                fight.Manual = control;
            }
        }

        Assert.True(control.Turns.Count >= 2);
        Assert.Same(control.Turns[0], control.Turns[1]);
    }

    // combat.pas:111 and cbtacts.pas:288-290: a surprised party loses its first round, and the surprise is then spent.
    [Fact]
    public void ASurprisedPartyActsInTheSecondRound()
    {
        var machine = Machine((16, Main([
            0x09, .. Byte(0), .. At(ScriptMachine.InDungeonAddress),
            0x09, .. Byte(1), .. At(0x7ECB),
            0x0B, .. Byte(5), .. Byte(1), .. Byte(20),
            0x24,
            0x00])));
        machine.MonsterSource = id => Monster(id, side: 1, hitPoints: 10);
        machine.Party = [Member(true)];

        var start = machine.StartNewGame().OfType<CombatEvent>().Single().Start;

        Assert.Equal(start!.RoundLimit, start.RoundNumber);
        Assert.Equal(0, machine.Memory[0x7ECB]);
    }

    [Fact]
    public void ADuelRunsTheFightWithNoMonstersAndIsOverAfterwards()
    {
        var machine = Machine((16, Main([0x24, 0x00])));
        machine.DuelFlag = true;

        var events = machine.StartNewGame().ToArray();

        Assert.Single(events.OfType<CombatEvent>());
        Assert.False(machine.DuelFlag);
    }

    // eclvm.pas:975-977: the monsters come no nearer than the open cells ahead.
    [Fact]
    public void CombatBringsTheMonstersNoFartherThanTheWallAhead()
    {
        // No map is loaded, so no cell ahead is open.
        var machine = Machine((16, Main([
            0x0B, .. Byte(5), .. Byte(1), .. Byte(20),
            0x09, .. Byte(2), .. At(0x7EC1),
            0x24, 0x00])));
        machine.MonsterSource = id => Monster(id, side: 1, hitPoints: 10);

        _ = machine.StartNewGame().ToArray();

        Assert.Equal(0, machine.Memory[0x7EC1]);
    }

    // postcbt.pas:559-567: with the party out of play the result is $80 and no loot is offered.
    [Fact]
    public void ADefeatedPartyGetsTheDefeatResultAndNoLoot()
    {
        var machine = Machine((16, Main([0x24, 0x00])));
        var fallen = Member(false);
        fallen.Status = ModernGoldBox.Core.Characters.CreatureStatus.Dead;
        machine.Party = [fallen];

        var events = machine.StartNewGame().ToArray();

        Assert.Equal(0x80, machine.CombatResult);
        Assert.Empty(events.OfType<PostCombatEvent>());
        Assert.Contains(new PartyDestroyedEvent(InCombat: true), events);
    }

    // eclvm.pas:1690 and 1826-1827 (DKK): once the party is defeated no further instruction runs.
    [Fact]
    public void ADefeatedPartyStopsTheScript()
    {
        var machine = Machine((16, Main([
            0x2E, .. Byte(0xE0), .. Byte(0), .. Byte(6), .. Byte(200), .. Byte(0),
            0x09, .. Byte(7), .. At(0x7EC1),
            0x00])));
        machine.Party = [Member(true)];

        _ = machine.StartNewGame().ToArray();

        Assert.True(machine.PartyDefeated);
        Assert.NotEqual(7, machine.Memory[0x7EC1]);
    }

    private static DeathKnightsCharacter Monster(byte id, sbyte side, byte hitPoints)
    {
        var monster = Member(true);
        return monster.With(_w => {
            _w.Identity = monster.Identity.With(_w => { _w.Name = $"M{id}"; });
            _w.HitPoints = monster.HitPoints.With(_w => { _w.Current = hitPoints; _w.Maximum = hitPoints; });
            _w.Combat = monster.Combat.With(_w => { _w.Side = side; _w.LevelUndead = 0; });
         });
    }

    // eclvm.pas:1248-1257 (EclClock): three minutes on the clock, unit 1 (the clock starts all zero in a new game).
    [Fact]
    public void ClockAdvancesTheZoneClockByTheAmountOfTheUnit()
    {
        var machine = Machine((16, Main([0x34, .. Byte(3), .. Byte(1), 0x00])));
        machine.Party = [Member(true)];

        _ = machine.StartNewGame().ToArray();

        Assert.Equal(3, machine.Memory[0x4BC7]);
    }

    // eclvm.pas:1256 and gametime.pas:64-: the clock ages the party's timed effects, and one that runs out is removed.
    [Fact]
    public void ClockTimesOutTheEffectsOfTheParty()
    {
        var machine = Machine((16, Main([0x34, .. Byte(1), .. Byte(3), 0x00])));
        var member = Member(true);
        member.Effects = [new Effect(5, 1, 0, 0), new Effect(6, 0, 0, 0)];
        machine.Party = [member];

        _ = machine.StartNewGame().ToArray();

        Assert.Equal([6], machine.Party[0].Effects.Select(effect => (int)effect.Id));
    }

    // eclvm.pas:1497-1540 (EclAwardExperience): the amount is split over the classes of each enabled member.
    [Fact]
    public void AwardExperienceGivesTheEnabledMembersAShareForEachClass()
    {
        var machine = Machine((16, Main([0x41, .. Byte(1), .. Word(600), 0x00])));
        var first = Member(true);
        first.Progression.ClassLevels = [3, 0, 2, 0, 0, 0, 0, 0];
        var second = Member(false);
        second.Progression.ClassLevels = [3, 0, 2, 0, 0, 0, 0, 0];
        var before = (first.Progression.Experience, second.Progression.Experience);
        const int classes = 2;
        machine.Party = [first, second];

        _ = machine.StartNewGame().ToArray();

        Assert.Equal((before.Item1 + 600 / classes, before.Item2), (machine.Party[0].Progression.Experience, machine.Party[1].Progression.Experience));
    }

    // eclvm.pas:1286-1298 (EclWho): the prompt goes to the host, which picks the current member.
    [Fact]
    public void WhoAsksTheHostWithItsPrompt()
    {
        var machine = Machine((16, Main([0x39, .. Text("WHO WILL BUY?"), 0x00])));
        machine.Party = [Member(true)];

        var events = machine.StartNewGame().ToArray();

        Assert.Equal("WHO WILL BUY?", Assert.IsType<WhoEvent>(Assert.Single(events)).Prompt);
    }

    [Fact]
    public void AwardExperienceToOneNamesTheCurrentCharacter()
    {
        var machine = Machine((16, Main([0x41, .. Byte(0), .. Word(100), 0x00])));
        machine.Party = [Member(true), Member(true)];
        machine.Party[0].Progression.ClassLevels = [3, 0, 0, 0, 0, 0, 0, 0];
        var before = machine.Party[1].Progression.Experience;

        var events = machine.StartNewGame().ToArray();

        Assert.Equal(before, machine.Party[1].Progression.Experience);
        // eclvm.pas:1530: TextRend.PauseOnly follows the message.
        Assert.Equal(2, events.Length);
        Assert.EndsWith(" gains experience!", Assert.IsType<TextEvent>(events[0]).Text);
        Assert.IsType<PauseEvent>(events[1]);
    }

    // eclvm.pas:864-960 (EclCheckParty): $7C19 reads Charisma; the lowest, highest and average go to the three addresses, then found.
    [Fact]
    public void CheckPartyReportsTheLowestHighestAndAverageCharisma()
    {
        var machine = Machine((16, Main([0x1E, .. Word(0x7C19), .. Byte(0), .. At(Scratch), .. At(Scratch + 1), .. At(Scratch + 2), .. At(Scratch + 3), 0x00])));
        machine.Party = [WithCharisma(Member(true), 9), WithCharisma(Member(true), 15), WithCharisma(Member(true), 12)];

        _ = machine.StartNewGame().ToArray();

        Assert.Equal([9, 15, 12, 0], Enumerable.Range(0, 4).Select(i => (int)machine.Memory[(ushort)(Scratch + i)]));
    }

    // eclvm.pas:893-896: the game's script names the field by its address (operand type 1), which is the code itself.
    [Fact]
    public void CheckPartyTakesAWordAddressAsTheCode()
    {
        var machine = Machine((16, Main([0x1E, .. At(0x7C19), .. Byte(0), .. At(Scratch), .. At(Scratch + 1), .. At(Scratch + 2), .. At(Scratch + 3), 0x00])));
        machine.Party = [WithCharisma(Member(true), 9), WithCharisma(Member(true), 15)];

        _ = machine.StartNewGame().ToArray();

        Assert.Equal([9, 15, 12, 0], Enumerable.Range(0, 4).Select(i => (int)machine.Memory[(ushort)(Scratch + i)]));
    }

    // eclvm.pas:906-914: attribute 0 asks whether any member has the effect; the three values are 0.
    [Fact]
    public void CheckPartyWithAttributeZeroLooksForTheEffect()
    {
        var machine = Machine((16, Main([0x1E, .. Word(0), .. Byte(32), .. At(Scratch), .. At(Scratch + 1), .. At(Scratch + 2), .. At(Scratch + 3), 0x00])));
        var carrier = Member(true);
        carrier.Effects = [new Effect(32, 3, 0, 0)];
        machine.Party = [Member(true), carrier];

        _ = machine.StartNewGame().ToArray();

        Assert.Equal([0, 0, 0, 1], Enumerable.Range(0, 4).Select(i => (int)machine.Memory[(ushort)(Scratch + i)]));
    }

    private static DeathKnightsCharacter WithCharisma(DeathKnightsCharacter character, byte value)
    {
        character.Abilities[(int)Ability.Charisma].Current = value;
        return character;
    }

    private static DeathKnightsCharacter WithItems(DeathKnightsCharacter character, params (byte Type, bool Equipped)[] items) =>
        character.With(_w => _w.Items = items
            .Select(i => new Item("", i.Type, [0, 0, 0], 0, 0, i.Equipped, 0, false, 1, 1, 0, 0, 0, 0, null)).ToArray());

    // eclvm.pas:1115-1143 (EclFindItem): equal when any member has an item of the type; IF = ($16) runs the next command on equal.
    [Theory]
    [InlineData(7, 1)]
    [InlineData(9, 0)]
    public void FindItemSetsTheComparisonFromTheWholeParty(byte type, int expected)
    {
        var machine = Machine((16, Main([0x32, .. Byte(type), 0x16, 0x09, .. Byte(1), .. At(Scratch), 0x00])));
        machine.Party = [WithItems(Member(true), (3, false)), WithItems(Member(true), (5, false), (7, false))];

        _ = machine.StartNewGame().ToArray();

        Assert.Equal(expected, machine.Memory[Scratch]);
    }

    // eclvm.pas:1453-1464 (EclFindSpecial): the current character's effect.
    [Fact]
    public void FindSpecialLooksForTheEffectOnTheCurrentCharacter()
    {
        var machine = Machine((16, Main([0x3F, .. Byte(32), 0x16, 0x09, .. Byte(1), .. At(Scratch), 0x3F, .. Byte(33), 0x16, 0x09, .. Byte(1), .. At(Scratch + 1), 0x00])));
        var current = Member(true);
        current.Effects = [new Effect(32, 3, 0, 0)];
        machine.Party = [current, Member(true)];

        _ = machine.StartNewGame().ToArray();

        Assert.Equal(1, machine.Memory[Scratch]);
        Assert.Equal(0, machine.Memory[Scratch + 1]);
    }

    // eclvm.pas:1466-1495 (EclDestroyItems): every item of the type leaves every member, equipped or not.
    [Fact]
    public void DestroyItemsTakesTheTypeFromEveryMember()
    {
        var machine = Machine((16, Main([0x40, .. Byte(7), 0x00])));
        machine.Party = [WithItems(Member(true), (7, true), (3, false)), WithItems(Member(false), (7, false))];

        _ = machine.StartNewGame().ToArray();

        Assert.Equal([3], machine.Party[0].Items.Select(i => (int)i.Type));
        Assert.Empty(machine.Party[1].Items);
    }

    // eclvm.pas:1478-1483: an equipped item with a special is put away (its effect taken off) before it is removed.
    [Fact]
    public void DestroyItemsPutsAwayAnEquippedItemWithASpecialFirst()
    {
        var machine = Machine((16, Main([0x40, .. Byte(7), 0x00])));
        var member = WithItems(Member(true), (7, true));
        member.Items[0].Special = 0x83; // 3: Strength is worked out again (viewchar.pas:ToggleItemEffect)
        machine.Party = [member];

        _ = machine.StartNewGame().ToArray();

        Assert.Empty(machine.Party[0].Items);
    }

    // eclvm.pas:1062-1085 (EclRob) with eclmenu.pas:852 (RobMoney): 0 robs the current character only; chance 0 keeps the items.
    [Fact]
    public void RobTakesAPercentageOfTheCurrentCharactersMoney()
    {
        var machine = Machine((16, Main([0x28, .. Byte(0), .. Byte(50), .. Byte(0), 0x00])));
        var first = Member(true);
        first.Money.Steel = 100;
        var current = Member(true);
        current.Money.Steel = 100;
        machine.Party = [current, first];

        _ = machine.StartNewGame().ToArray();

        Assert.Equal((50, 100), (machine.Party[0].Money.Steel, machine.Party[1].Money.Steel));
    }

    // eclmenu.pas:UpdateEclDisplay (927-944): the map event and the wall ahead are read again from the party's cell.
    [Fact]
    public void UpdatingTheDisplayReadsTheCellAgain()
    {
        var machine = Machine((16, Script([0x00], [0x2D, .. Word(0xADCC + 0x7FFF), 0x00], [0x00])));
        machine.Memory[0x4BE6] = 1; // in a dungeon
        machine.Resume(7, 13, MapFacing.North, mapEvent: 9, wallAhead: 9);

        var seen = false;
        foreach (var item in machine.Look())
        {
            if (item is CommandEvent { Opcode: 0x2D })
            {
                seen = true;
                Assert.Equal((0, 0), ((int)machine.Memory.Event, (int)machine.Memory.WallAhead));
            }
        }

        Assert.True(seen);
    }

    private static DeathKnightsCharacter Member(bool enabled, params (int Slot, byte Spell, bool Pending)[] memorized)
    {
        var character = new ChampionsCharacterImporter()
            .ImportCharacter(ChampionsCharacterImporterTests.Source()).Character;
        return character.With(_w => {
            _w.Enabled = enabled;
            _w.Spells = character.Spells!.With(_w => {
                _w.Memorized = memorized.Select(m => new MemorizedSpell(m.Slot, m.Spell, m.Pending)).ToArray();
             });
         });
    }

    // User, 2027-01-01: Vingaard's dark figures are announced. ECL1 script 33 starts their fight at $95CF with the menu choice
    // in $7F82 (2 is Hurry On).
    [Theory]
    [InlineData(2, "THEY FOLLOW AND ATTACK!")]
    [InlineData(1, "THEY ATTACK!")]
    public void VingaardsDarkFiguresAreAnnounced(byte choice, string expected)
    {
        // SAVE the choice, GOTO $95CF, and EXIT there; the code starts at $8014.
        byte[] start = [0x09, .. Byte(choice), .. At(0x7F82), 0x01, .. Word(0x95CF)];
        byte[] main = [.. start, .. new byte[0x95CF - 0x8014 - start.Length], 0x00];
        var machine = Machine((16, Main([0x20, .. Byte(33)])), (33, Main(main)));

        var events = machine.StartNewGame().ToList();

        Assert.Equal(expected, Assert.Single(events.OfType<TextEvent>()).Text);
        Assert.Single(events.OfType<PauseEvent>());
    }

    private static ScriptMachine Machine(params (byte Id, byte[] Block)[] scripts) =>
        Machine(new Fixed(), scripts);

    private static ScriptMachine Machine(IRandom random, params (byte Id, byte[] Block)[] scripts) =>
        new(
            id => scripts.Single(script => script.Id == id).Block,
            _ => new GeoMapCodec().Read(new byte[GeoMapCodec.SerializedLength]),
            random);

    private static byte[] Main(params byte[] code) => Script([0x00], [0x00], code);

    // A block: a two-byte prefix, then five header entries and the code.
    private static byte[] Script(byte[] beforeMove, byte[] afterMove, byte[] main)
    {
        const int header = 20;
        var mainAt = (ushort)(0x8000 + header);
        var beforeAt = (ushort)(mainAt + main.Length);
        var afterAt = (ushort)(beforeAt + beforeMove.Length);
        byte[] Entry(ushort address) => [0, .. Word(address)];
        return
        [
            0, 0,
            .. Entry(beforeAt), .. Entry(afterAt), .. Entry(mainAt), .. Entry(mainAt), .. Entry(mainAt),
            .. main, .. beforeMove, .. afterMove,
        ];
    }

    private static byte[] Byte(byte value) => [0, value];

    private static byte[] At(int address) => [1, (byte)address, (byte)(address >> 8)];

    private static byte[] Word(int value) => [2, (byte)value, (byte)(value >> 8)];

    // Packed six-bit characters, four to three bytes (eclmenu.pas:658-704).
    private static byte[] Text(string text)
    {
        var bytes = new List<byte>();
        for (var start = 0; start < text.Length; start += 4)
        {
            var bits = 0;
            var count = Math.Min(4, text.Length - start);
            for (var index = 0; index < 4; index++)
            {
                bits = bits << 6 | (index < count ? text[start + index] & 0x3F : 0);
            }
            var packed = new[] { (byte)(bits >> 16), (byte)(bits >> 8), (byte)bits };
            bytes.AddRange(packed.Take(Math.Min(3, count)));
        }
        return [0x80, (byte)bytes.Count, .. bytes];
    }

    private static byte[] Print(string text) => [0x12, .. Text(text)];

    private sealed class Fixed : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) => minimumInclusive;
    }
}
