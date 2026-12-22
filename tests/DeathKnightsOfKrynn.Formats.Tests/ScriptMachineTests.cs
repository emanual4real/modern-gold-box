using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Formats.Import;
using DeathKnightsOfKrynn.Formats.Scripting;
using ModernGoldBox.Engine;
using ModernGoldBox.Formats;

namespace DeathKnightsOfKrynn.Formats.Tests;

public sealed class ScriptMachineTests
{
    private const ushort Scratch = 0x4C40;

    // gameinit.pas:252-259 and eclvm.pas:1748-1756, 1791.
    [Fact]
    public void ANewGameRunsScript16FromItsStartingPlace()
    {
        var machine = Machine((16, Main(0x1D, 0x00)));

        var events = machine.StartNewGame().ToArray();

        Assert.IsType<ContinueEvent>(Assert.Single(events));
        Assert.Equal((7, 13, MapFacing.East), (machine.Memory.X, machine.Memory.Y, machine.Memory.Facing));
        Assert.Equal(3, machine.Memory[ScriptMachine.DifficultyAddress]);
        Assert.Equal(16, machine.Memory[ScriptMachine.ScriptIdAddress]);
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
            [new MapLoadedEvent(36), new ContinueEvent(), new TextEvent("BEFORE", true), new TextEvent("AFTER", true)],
            events);
        Assert.Equal(36, machine.Memory[ScriptMachine.ScriptIdAddress]);
        Assert.Equal(36, machine.Memory[ScriptMachine.GeoMapAddress]);
        Assert.Equal(1, machine.Memory.Y);
    }

    // eclvm.pas:1002-1027, 255-259 and 577-587.
    [Fact]
    public void OnGosubPicksByIndexAndReturns()
    {
        // ON GOSUB $8014's choice 1: the offsets count from the code start.
        byte[] code =
        [
            0x26, .. Byte(1), .. Byte(2), .. Word(0x8028), .. Word(0x802C),
            .. Print("BACK"), 0x00,
        ];
        var padded = new byte[0x2C - 0x14];
        code.CopyTo(padded, 0);
        var machine = Machine((16, Main([.. padded, .. Print("SECOND"), 0x13])));

        var texts = machine.StartNewGame().Cast<TextEvent>().Select(item => item.Text);

        Assert.Equal(["SECOND", "BACK"], texts);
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
            0x2D, .. Word(0xC01E),
            0x00])));

        _ = machine.StartNewGame().ToArray();

        Assert.Equal(0, machine.Memory.X);
    }

    [Fact]
    public void ACommandThatIsNotImplementedStopsTheScript() =>
        Assert.Throws<NotSupportedException>(
            () => Machine((16, Main([0x36, .. Byte(1), .. Byte(1)]))).StartNewGame().ToArray());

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

    // eclvm.pas:328-361 (EclLoadCharacter): the argument is a position in the party.
    [Fact]
    public void LoadCharacterMakesTheMemberAtThePositionCurrent()
    {
        var machine = Machine((16, Main([0x0A, .. Byte(2), 0x00])));
        machine.Party = [Member(true), Member(true), Member(true)];

        _ = machine.StartNewGame().ToArray();

        Assert.Equal(2, machine.CurrentIndex);
        Assert.False(machine.CharacterNotFound);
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
        Assert.Contains(new MemorizedSpell(4, 3, true), machine.Party[1].Spells!.Memorized);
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
        machine.MonsterSource = id => Monster(id, side: 1, hitPoints: 10) with
        {
            Combat = Monster(id, side: 1, hitPoints: 10).Combat with { LevelUndead = 3 },
        };

        _ = machine.StartNewGame().ToArray();

        Assert.Equal(63, machine.LoadedMonsterCount);
        Assert.Equal(63, machine.Monsters.Count);
        // The count of undead is of the monsters read, not of their copies (eclvm.pas:417).
        Assert.Equal(2, machine.UndeadCount);
    }

    [Fact]
    public void ClearMonstersForgetsTheLoadedMonsters()
    {
        var machine = Machine((16, Main([0x0B, .. Byte(5), .. Byte(2), .. Byte(20), 0x1C, 0x00])));
        machine.MonsterSource = id => Monster(id, side: 1, hitPoints: 10);

        _ = machine.StartNewGame().ToArray();

        Assert.Empty(machine.Monsters);
        Assert.Equal(0, machine.LoadedMonsterCount);
    }

    private static DeathKnightsCharacter Monster(byte id, sbyte side, byte hitPoints)
    {
        var monster = Member(true);
        return monster with
        {
            Identity = monster.Identity with { Name = $"M{id}" },
            HitPoints = monster.HitPoints with { Current = hitPoints, Maximum = hitPoints },
            Combat = monster.Combat with { Side = side, LevelUndead = 0 },
        };
    }

    private static DeathKnightsCharacter Member(bool enabled, params (int Slot, byte Spell, bool Pending)[] memorized)
    {
        var character = new ChampionsCharacterImporter()
            .ImportCharacter(ChampionsCharacterImporterTests.Source()).Character;
        return character with
        {
            Enabled = enabled,
            Spells = character.Spells! with
            {
                Memorized = memorized.Select(m => new MemorizedSpell(m.Slot, m.Spell, m.Pending)).ToArray(),
            },
        };
    }

    private static ScriptMachine Machine(params (byte Id, byte[] Block)[] scripts) =>
        new(
            id => scripts.Single(script => script.Id == id).Block,
            _ => new GeoMapCodec().Read(new byte[GeoMapCodec.SerializedLength]),
            new Fixed());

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
