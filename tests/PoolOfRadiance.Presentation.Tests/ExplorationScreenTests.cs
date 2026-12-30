using ModernGoldBox.Core.Items;
using ModernGoldBox.Core;
using ModernGoldBox.Formats;
using ModernGoldBox.Presentation;
using PoolOfRadiance.Core.Characters;
using PoolOfRadiance.Formats.Scripting;

namespace PoolOfRadiance.Presentation.Tests;

public sealed class ExplorationScreenTests
{
    // OVL34.PAS:Put8x8Symbol's bank ranges. Every symbol of the test banks has the color of its bank and place.
    [Theory]
    [InlineData(1, 0)]
    [InlineData(45, 44)]
    [InlineData(46, 0)]
    [InlineData(116, 0)]
    [InlineData(186, 0)]
    [InlineData(256, 0)]
    [InlineData(286, 30)]
    public void ASymbolNumberPicksItsBankAndPlace(int number, int place)
    {
        var graphics = Graphics();
        graphics.LoadWallSet(3, 0, 1);

        Assert.Equal(place % 16, graphics.Symbol(number)![0]);
    }

    // OVL29.PAS:LoadWallSet: symbols from 45 move by the first slot's base, lower ones stay.
    [Fact]
    public void AWallSetInTheSecondSlotMovesItsSymbols()
    {
        var graphics = Graphics();
        graphics.LoadWallSet(3, 1, 2);

        Assert.Equal(44, graphics.WallSymbol(6, 0));
        Assert.Equal(46 + 70, graphics.WallSymbol(6, 1));
        Assert.Equal(0, graphics.WallSymbol(1, 0));
    }

    [Fact]
    public void ArrowsMoveAndLettersChooseCommands()
    {
        var canvas = new IndexedCanvas(320, 200);
        var screen = Screen();
        screen.Draw(canvas);

        screen.PressKey(canvas, (char)72, extended: true);
        screen.PressKey(canvas, (char)75, extended: true);
        screen.PressKey(canvas, 'A', extended: false);
        screen.PressKey(canvas, 'S', extended: false);

        Assert.Equal((14, 1, 4), (screen.Party.Column, screen.Party.Row, screen.Party.Facing));
        Assert.True(screen.AreaMapShown);
        Assert.True(screen.Party.Searching);
    }

    // A port addition (user): a wall the party can walk through is a secret door on the area map once walked through.
    [Fact]
    public void WalkingThroughASecretWallRevealsIt()
    {
        // Sokal Keep's block 21, whose wall type 4 can be walked through: the side west of the start.
        var scripts = Scripts(step: [0x00], search: [0x00], setUp: [0x00]);
        scripts.Memory[0x49C5] = 21;
        var sides = new byte[256];
        var barriers = new byte[256];
        sides[1 * 16 + 15] = 0x04;
        barriers[1 * 16 + 15] = 0x40;
        var explored = new ExploredCells();
        var screen = new ExplorationScreen(
            Graphics(), new CanvasText(new byte[CanvasText.GlyphCount * 8]),
            new GeoMap(new byte[256], sides, new byte[256], barriers),
            [new PoolOfRadiance.Core.Characters.PoolCharacter { Name = "ONE", CurrentHitPoints = 10 }],
            new PoolOfRadiance.Core.Exploration.PartyExploration((_, _, _) => 1), scripts, explored: explored);
        var canvas = new IndexedCanvas(320, 200);
        Assert.False(explored.IsDoorRevealed(21, 15, 1, MapFacing.West));

        screen.PressKey(canvas, (char)72, extended: true);

        Assert.True(explored.IsDoorRevealed(21, 15, 1, MapFacing.West));
        Assert.True(explored.IsDoorRevealed(21, 14, 1, MapFacing.East) is false);
    }

    [Fact]
    public void CastAsksTheHostForTheCastingScreen()
    {
        var canvas = new IndexedCanvas(320, 200);
        var screen = Screen();
        screen.Draw(canvas);

        screen.PressKey(canvas, 'C', extended: false);
        // OVL14.PAS:366-368.
        Assert.True(screen.CastRequested);
    }

    // OVL03.PAS:RunWilderness (2341-2380): the step entry runs before the command and the search entry after it.
    [Fact]
    public void AMoveRunsTheStepEntryThenTheSearchEntry()
    {
        // Each entry stores the party's column.
        var scripts = Scripts(step: [.. SaveColumn(0x4C40), 0x00], search: [.. SaveColumn(0x4C41), 0x00], setUp: [0x00]);
        var canvas = new IndexedCanvas(320, 200);
        var screen = Screen(scripts);

        screen.PressKey(canvas, (char)72, extended: true);

        Assert.Equal((15, 14), (scripts.Memory[0x4C40], scripts.Memory[0x4C41]));
    }

    // OVL03.PAS:2370-2371: the square before the command is in $49F0 and $49F1; New Phlan's "you must leave" puts the
    // party back there.
    [Fact]
    public void AScriptSendsThePartyBackToTheSquareItCameFrom()
    {
        byte[] sendBack = [0x09, 1, 0xF0, 0x49, 1, 0x4B, 0xC0, 0x09, 1, 0xF1, 0x49, 1, 0x4C, 0xC0, 0x00];
        var screen = Screen(Scripts(step: [0x00], search: sendBack, setUp: [0x00]));

        screen.PressKey(new IndexedCanvas(320, 200), (char)72, extended: true);

        Assert.Equal((15, 1), (screen.Party.Column, screen.Party.Row));
    }

    [Fact]
    public void AScriptQuestionTakesTheKeysUntilAnswered()
    {
        // A menu of one word, "AB" packed, its choice stored at $4C42.
        byte[] menu = [43, 1, 0x42, 0x4C, 0, 1, 0x80, 2, 0x04, 0x20, 0x00];
        var canvas = new IndexedCanvas(320, 200);
        var screen = Screen(Scripts(step: [0x00], search: menu, setUp: [0x00]));

        screen.PressKey(canvas, (char)72, extended: true);
        Assert.True(screen.ScriptRunning);
        screen.PressKey(canvas, (char)72, extended: true);
        Assert.Equal(14, screen.Party.Column);
        screen.PressKey(canvas, 'A', extended: false);

        Assert.False(screen.ScriptRunning);
    }

    // OVL03.PAS:RunWilderness (2341-2343): the setup entry runs as the game begins, and can place the party.
    [Fact]
    public void TheSetUpEntryPlacesTheParty()
    {
        var screen = Screen(Scripts(step: [0x00], search: [0x00], setUp: [0x09, 0, 3, 1, 0x4B, 0xC0, 0x00]));

        screen.Start(new IndexedCanvas(320, 200));

        Assert.Equal(3, screen.Party.Column);
    }

    // OVL03.PAS:ChoosePartyMemberCommand: the choice moves the selected member.
    [Fact]
    public void AScriptAsksForAPartyMember()
    {
        var scripts = Scripts(step: [0x00], search: [0x00], setUp: [57, 0, 7, 0x00]);
        var members = new TwoMembers();
        scripts.Memory.Party = members;
        var canvas = new IndexedCanvas(320, 200);
        var screen = Screen(scripts);

        screen.Start(canvas);
        screen.PressKey(canvas, (char)80, extended: true);
        screen.PressKey(canvas, '\r', extended: false);

        Assert.Equal((false, 1), (screen.ScriptRunning, members.Selected));
    }

    private sealed class TwoMembers : IPoolScriptParty
    {
        public IReadOnlyList<PoolOfRadiance.Core.Characters.PoolCharacter> Members { get; } = [new() { Name = "ONE" }, new() { Name = "TWO" }];

        public int Selected { get; set; }

        public void RemoveSelected()
        {
        }

        public int Passed { get; private set; }

        public IReadOnlyList<long> PassMinutes(int minutes)
        {
            Passed += minutes;
            return [0, minutes, 0, 0, 0, 0, 0];
        }

        public void ItemsChanged(PoolOfRadiance.Core.Characters.PoolCharacter member)
        {
        }

        public void Join(PoolOfRadiance.Core.Characters.PoolCharacter member)
        {
        }
    }

    // OVL03.PAS:RunWilderness (2362-2368): a step entry that starts a block gives way to its area step, and the party does
    // not move.
    [Fact]
    public void ANewScriptBlockTakesTheCommandsPlace()
    {
        var scripts = Scripts(step: [32, 0, 5, 0x00], search: [0x00], setUp: [0x00]);
        // The new block's setup saves the column of a party that has not moved.
        byte[] entry = [0, 2, 0x14, 0x99];
        byte[] end = [0, 2, 0x1C, 0x99];
        scripts.Blocks = (_, _) => [0, 0, .. end, .. end, .. end, .. end, .. entry, .. SaveColumn(0x4C43), 0x00, 0x00];
        var screen = Screen(scripts);

        screen.PressKey(new IndexedCanvas(320, 200), (char)72, extended: true);

        Assert.Equal((15, 5, 15), (screen.Party.Column, (int)scripts.Block, (int)scripts.Memory[0x4C43]));
    }

    // A script that walks the party while it talks: the screen follows at each thing it shows.
    [Fact]
    public void TheViewFollowsAScriptThatMovesThePartyAsItSpeaks()
    {
        // Column 3, a menu of one word, then column 5.
        byte[] setUp =
        [
            0x09, 0, 3, 1, 0x4B, 0xC0,
            43, 1, 0x42, 0x4C, 0, 1, 0x80, 2, 0x04, 0x20,
            0x09, 0, 5, 1, 0x4B, 0xC0,
            0x00,
        ];
        var canvas = new IndexedCanvas(320, 200);
        var screen = Screen(Scripts(step: [0x00], search: [0x00], setUp: setUp));

        screen.Start(canvas);
        Assert.Equal((true, 3), (screen.ScriptRunning, screen.Party.Column));
        screen.PressKey(canvas, 'A', extended: false);

        Assert.Equal((false, 5), (screen.ScriptRunning, screen.Party.Column));
    }

    [Fact]
    public void AScriptCommandNotPortedSaysSoAndThePartyStillMoves()
    {
        var canvas = new IndexedCanvas(320, 200);
        // Command 32 with block 25, which this machine does not have.
        var screen = Screen(Scripts(step: [32, 0, 25, 0x00], search: [0x00], setUp: [0x00]));

        screen.PressKey(canvas, (char)72, extended: true);

        Assert.Equal((14, "Not ported yet."), (screen.Party.Column, screen.Message));
    }

    // OVL03.PAS:RunAreaEventCommand: the script waits while the party is in the shop, then goes on.
    [Fact]
    public void AScriptOpensAShopAndGoesOnWhenItIsLeft()
    {
        // The shop is asked for in word $6E6C; after it the script puts the party in column 5.
        byte[] setUp = [0x09, 0, 1, 1, 0x6C, 0x6E, 36, 0x09, 0, 5, 1, 0x4B, 0xC0, 0x00];
        var canvas = new IndexedCanvas(320, 200);
        var screen = Screen(Scripts(step: [0x00], search: [0x00], setUp: setUp));

        screen.Start(canvas);
        Assert.Equal((ShopTempleKind.Shop, true), (screen.VisitRequested, screen.ScriptRunning));

        screen.EndVisit(canvas);

        Assert.Equal((null, false, 5), (screen.VisitRequested, screen.ScriptRunning, screen.Party.Column));
    }

    // OVL03.PAS:2106-2110: the script waits while the party is in the party menu.
    [Fact]
    public void AScriptOpensATrainingHallAndGoesOnWhenItIsLeft()
    {
        byte[] setUp = [56, 0, 0, 0x09, 0, 5, 1, 0x4B, 0xC0, 0x00];
        var canvas = new IndexedCanvas(320, 200);
        var screen = Screen(Scripts(step: [0x00], search: [0x00], setUp: setUp));

        screen.Start(canvas);
        Assert.Equal(((byte?)0, true), (screen.TrainingRequested, screen.ScriptRunning));

        screen.EndVisit(canvas);

        Assert.Equal((null, false, 5), (screen.TrainingRequested, screen.ScriptRunning, screen.Party.Column));
    }

    [Fact]
    public void AScriptMakesThePartyCamp()
    {
        var canvas = new IndexedCanvas(320, 200);
        var screen = Screen(Scripts(step: [0x00], search: [0x00], setUp: [56, 0, 9, 0x00]));

        screen.Start(canvas);

        Assert.Equal((true, false), (screen.CampRequested, screen.ScriptRunning));
    }

    // OVL03.PAS:614, ReadStringCommand: the host passes typed characters while the script waits for them.
    [Fact]
    public void AScriptAskingForAWordTakesText()
    {
        byte[] setUp = [16, 0, 6, 1, 0x00, 0x4A, 0x00];
        var canvas = new IndexedCanvas(320, 200);
        var screen = Screen(Scripts(step: [0x00], search: [0x00], setUp: setUp));

        screen.Start(canvas);
        Assert.True(screen.TakesText);
        screen.PressKey(canvas, '\r', extended: false);

        Assert.False(screen.TakesText);
    }

    // OVL14.PAS:DoWildernessMenu: a locked door asks what to try; a strength of 25 bashes it and the party steps through.
    [Fact]
    public void ALockedDoorAsksAndABashStepsThrough()
    {
        var member = new PoolOfRadiance.Core.Characters.PoolCharacter { Name = "ONE", CurrentHitPoints = 10 };
        member.Abilities[(int)PoolOfRadiance.Core.Characters.Ability.Strength] = 25;
        var canvas = new IndexedCanvas(320, 200);
        var screen = new ExplorationScreen(
            Graphics(), new CanvasText(new byte[CanvasText.GlyphCount * 8]),
            new GeoMapCodec().Read(new byte[GeoMapCodec.SerializedLength]), [member],
            new PoolOfRadiance.Core.Exploration.PartyExploration((_, _, _) => 2));

        screen.PressKey(canvas, (char)72, extended: true);
        Assert.Equal((true, 15), (screen.ScriptRunning, screen.Party.Column));
        screen.PressKey(canvas, 'B', extended: false);

        Assert.Equal((false, 14), (screen.ScriptRunning, screen.Party.Column));
    }

    // OVL14.PAS:400, 407 and 554-557: a turn sounds as a step, a way that does not open as SoundNoAction.
    [Fact]
    public void TurnsAndWallsAreHeard()
    {
        var canvas = new IndexedCanvas(320, 200);
        var heard = new List<ushort>();
        var screen = new ExplorationScreen(
            Graphics(), new CanvasText(new byte[CanvasText.GlyphCount * 8]),
            new GeoMapCodec().Read(new byte[GeoMapCodec.SerializedLength]), [],
            new PoolOfRadiance.Core.Exploration.PartyExploration((_, _, _) => 0))
        {
            Sound = heard.Add,
        };

        screen.PressKey(canvas, (char)75, extended: true);
        screen.PressKey(canvas, (char)72, extended: true);

        Assert.Equal([(ushort)10, (ushort)7], heard);
    }

    // DECIDED (user, 2026-12-29): the Krynn mouse controls (menucore.pas): the view is the arrows, the party list
    // chooses a member.
    [Fact]
    public void ClicksWalkAndChooseAMember()
    {
        var scripts = Scripts(step: [0x00], search: [0x00], setUp: [0x00]);
        var members = new TwoMembers();
        scripts.Memory.Party = members;
        var canvas = new IndexedCanvas(320, 200);
        var screen = new ExplorationScreen(
            Graphics(), new CanvasText(new byte[CanvasText.GlyphCount * 8]),
            new GeoMapCodec().Read(new byte[GeoMapCodec.SerializedLength]), members.Members,
            new PoolOfRadiance.Core.Exploration.PartyExploration((_, _, _) => 1), scripts);
        screen.Draw(canvas);

        screen.PressClick(canvas, 8, 3);
        screen.PressClick(canvas, 17, 5);

        Assert.Equal((14, 1), (screen.Party.Column, members.Selected));
    }

    // OVL14.PAS:235-300 and 388: a step off the map sets word 725 for the step entry, and then comes in at the other side.
    [Fact]
    public void TheStepScriptIsToldThePartyLeavesTheMap()
    {
        // Each step stores word $6DD5 at $4C40.
        byte[] step = [0x09, 1, 0xD5, 0x6D, 1, 0x40, 0x4C, 0x00];
        var scripts = Scripts(step: step, search: [0x00], setUp: [0x00]);
        var canvas = new IndexedCanvas(320, 200);
        var screen = Screen(scripts);
        screen.Party.Place(0, 1, 6);

        screen.PressKey(canvas, (char)72, extended: true);

        Assert.Equal((1, 15), ((int)scripts.Memory[0x4C40], screen.Party.Column));
    }

    // OVL03.PAS:RunAreaStep (2247-2292): word $6DD5 is cleared for a new block's entries, so the step off one area's map
    // is not taken for a step off the next one's.
    [Fact]
    public void ANewAreaIsNotToldOfTheStepThatLeftTheLastOne()
    {
        // The first block's step starts block 5, whose step stores word $6DD5 at $4C40 and 1 at $4C41.
        byte[] step = [0x09, 1, 0xD5, 0x6D, 1, 0x40, 0x4C, 0x09, 0, 1, 1, 0x41, 0x4C, 0x00];
        var scripts = Scripts(step: [32, 0, 5, 0x00], search: [0x00], setUp: [0x00]);
        scripts.Blocks = (_, number) => number == 5 ? Block(step, search: [0x00], setUp: [0x00]) : null;
        var canvas = new IndexedCanvas(320, 200);
        var screen = Screen(scripts);
        screen.Party.Place(0, 1, 6);

        screen.PressKey(canvas, (char)72, extended: true);

        Assert.Equal((0, 1), ((int)scripts.Memory[0x4C40], (int)scripts.Memory[0x4C41]));
    }

    // OVL03.PAS:RunCamp: the area's third entry runs before the camp, the fourth when it is broken up.
    [Fact]
    public void TheAreasEntriesRunRoundTheCamp()
    {
        var scripts = Scripts(step: [0x00], search: [0x00], setUp: [0x00]);
        var canvas = new IndexedCanvas(320, 200);
        var screen = Screen(scripts);

        Assert.True(screen.ReadyToCamp(canvas));
        screen.CampInterrupted(canvas);

        Assert.False(screen.ScriptRunning);
    }

    private static byte[] SaveColumn(int address) => [0x09, 1, 0x4B, 0xC0, 1, (byte)address, (byte)(address >> 8)];

    // A two-byte prefix, the five header addresses, then the code of the step, search and setup entries.
    private static PoolScriptMachine Scripts(byte[] step, byte[] search, byte[] setUp)
    {
        var scripts = new PoolScriptMachine(new SystemRandom());
        scripts.Load(Block(step, search, setUp));
        return scripts;
    }

    private static byte[] Block(byte[] step, byte[] search, byte[] setUp)
    {
        var start = 0x9914;
        byte[] Entry(int address) => [0, 2, (byte)address, (byte)(address >> 8)];
        return
        [
            0, 0,
            .. Entry(start), .. Entry(start + step.Length), .. Entry(start), .. Entry(start),
            .. Entry(start + step.Length + search.Length),
            .. step, .. search, .. setUp,
        ];
    }

    // A screen on the map of the land: the setup entry changes to block 25, whose setup asks for the map (word $49E6).
    private static (ExplorationScreen Screen, PoolScriptMachine Scripts, IndexedCanvas Canvas) Land(byte[] step)
    {
        var scripts = Scripts(step: [0x00], search: [0x00], setUp: [32, 0, 25, 0x00]);
        scripts.Blocks = (_, number) =>
            number == 25 ? Block(step, search: [0x00], setUp: [9, 0, 0, 1, 0xE6, 0x49, 0x00]) : null;
        var screen = Screen(scripts);
        var canvas = new IndexedCanvas(320, 200);
        screen.Start(canvas);
        return (screen, scripts, canvas);
    }

    // OVL14.PAS:441-450 and CheckMapCell: an arrow faces that way and steps one square, in twelve hours.
    [Fact]
    public void AnArrowStepsOneSquareOfTheLandInTwelveHours()
    {
        var (screen, scripts, canvas) = Land(step: [0x00]);

        screen.PressKey(canvas, (char)77, extended: true);

        Assert.Equal((1, 0, 2), (scripts.Memory[0x49C3], scripts.Memory[0x49C4], screen.Party.Facing));
        Assert.Equal(12, screen.Party.Clock[GameClockUnit.Hour]);
    }

    // OVL14.PAS:565-571: 255 in word $6DC9, written by the step script, stops the move.
    [Fact]
    public void TheStepScriptCanStopAMove()
    {
        var (screen, scripts, canvas) = Land(step: [9, 0, 255, 1, 0xC9, 0x6D, 0x00]);

        screen.PressKey(canvas, (char)77, extended: true);

        Assert.Equal((0, 0), (scripts.Memory[0x49C3], scripts.Memory[0x6DC9]));
    }

    // POOLVARS.PAS:922: the menu on the map has no Area, so its letters pick the same commands.
    [Fact]
    public void TheMapMenuHasNoArea()
    {
        var (screen, _, canvas) = Land(step: [0x00]);

        screen.PressKey(canvas, 'A', extended: false);
        screen.PressKey(canvas, 'S', extended: false);

        Assert.Equal((false, true), (screen.AreaMapShown, screen.Party.Searching));
    }

    // OVL14.PAS:375-410: a turn runs no script, and Look runs the search entry only.
    [Fact]
    public void TurnsRunNoScriptAndLookRunsOnlyTheSearchEntry()
    {
        // The step entry would put the party in column 3, the search entry in row 9.
        var screen = Screen(Scripts(
            step: [9, 0, 3, 1, 0x4B, 0xC0, 0x00], search: [9, 0, 9, 1, 0x4C, 0xC0, 0x00], setUp: [0x00]));
        var canvas = new IndexedCanvas(320, 200);

        screen.PressKey(canvas, (char)75, extended: true);
        Assert.Equal((15, 1, 4), (screen.Party.Column, screen.Party.Row, screen.Party.Facing));

        screen.PressKey(canvas, 'L', extended: false);
        Assert.Equal((15, 9), (screen.Party.Column, screen.Party.Row));
    }

    private static ExplorationScreen Screen(PoolScriptMachine? scripts = null) => new(
        Graphics(),
        new CanvasText(new byte[CanvasText.GlyphCount * 8]),
        new GeoMapCodec().Read(new byte[GeoMapCodec.SerializedLength]),
        [new PoolOfRadiance.Core.Characters.PoolCharacter { Name = "ONE", CurrentHitPoints = 10 }],
        new PoolOfRadiance.Core.Exploration.PartyExploration((_, _, _) => 1),
        scripts);

    // OVL03.PAS:418-438 and 546-557: a sprite away from the party is seen before the approach brings it up. The port
    // holds it for a moment, the original by the loading of the next picture.
    [Fact]
    public void ASpriteIsHeldBeforeItComesNearer()
    {
        // Show encounter (sprite 4, one step, no close-up), approach, then 1 is stored at $4C40.
        var scripts = Scripts(
            step: [0x00], search: [0x00], setUp: [12, 0, 4, 0, 1, 0, 255, 13, 9, 0, 1, 1, 0x40, 0x4C, 0x00]);
        var canvas = new IndexedCanvas(320, 200);
        var screen = Screen(scripts);

        screen.Start(canvas);
        Assert.Equal(0, scripts.Memory[0x4C40]);
        screen.Advance(canvas, 1000);

        Assert.Equal(1, scripts.Memory[0x4C40]);
    }

    // OVL18.PAS:57-107: the ending plays by itself, keys do not shorten it, and the game goes on after it.
    [Fact]
    public void TheEndingPlaysThroughWithoutKeys()
    {
        var screen = Screen(Scripts(step: [56, 0, 8, 0x00], search: [0x00], setUp: [0x00]));
        var canvas = new IndexedCanvas(320, 200);
        screen.Start(canvas);

        screen.PressKey(canvas, (char)72, true);
        screen.PressKey(canvas, 'x', false);
        Assert.True(screen.ScriptRunning);
        for (var tick = 0; tick < 1000 && screen.ScriptRunning; tick++)
        {
            screen.Advance(canvas, 1000);
        }

        Assert.False(screen.ScriptRunning);
    }

    // OVL10.PAS:970 and 1202-1205, a fight on the map of the land; OVL08.PAS:197-201, View in a fight.
    [Fact]
    public void ViewInAFightWaitsForTheSheetAndGoesOn()
    {
        var member = new PoolOfRadiance.Core.Characters.PoolCharacter
        {
            Name = "ONE", CombatSize = 1, CurrentHitPoints = 10, MaximumHitPoints = 10, Movement = 12,
        };
        var monster = new PoolOfRadiance.Core.Characters.PoolCharacter
        {
            Name = "ORC", Side = 1, CombatSize = 1, CurrentHitPoints = 10, MaximumHitPoints = 10, Movement = 6,
        };
        var screen = new PoolBattleScreen(Graphics(), new CanvasText(new byte[CanvasText.GlyphCount * 8]));
        var canvas = new IndexedCanvas(320, 200);
        screen.Show(
            canvas, new BattleEvent([member], [new EncounterGroup([monster], 1)], 2, 50, 0, 0),
            new PoolBattleGround(null, LandBlock: 1), MapFacing.North, new BaseItemTable([]), new SystemRandom(new Random(1)), 1);
        for (var tick = 0; tick < 500 && !screen.Waiting; tick++)
        {
            screen.Advance(canvas, 100);
        }

        screen.PressKey(canvas, 'V', false);
        for (var tick = 0; tick < 50 && screen.ViewRequest is null; tick++)
        {
            screen.Advance(canvas, 100);
        }
        Assert.Same(member, screen.ViewRequest);

        screen.CloseView(canvas);
        screen.Advance(canvas, 100);

        Assert.Null(screen.ViewRequest);
        Assert.True(screen.Waiting);

        // OVL08.PAS:250-262, Alt-Q: every member goes to the computer.
        screen.PressKey(canvas, (char)16, true);
        for (var tick = 0; tick < 50 && !member.QuickFight; tick++)
        {
            screen.Advance(canvas, 100);
        }
        Assert.True(member.QuickFight);
    }

    // OVL31.PAS:490-498: a body is the cell's own tile, BodyTile $1F, tile 39 of the arena's set.
    [Fact]
    public void AFallenMemberLeavesABodyOnTheArena()
    {
        var member = new PoolOfRadiance.Core.Characters.PoolCharacter
        {
            Name = "ONE", CombatSize = 1, CurrentHitPoints = 10, MaximumHitPoints = 10, Movement = 12,
        };
        var monster = new PoolOfRadiance.Core.Characters.PoolCharacter
        {
            Name = "ORC", Side = 1, CombatSize = 1, CurrentHitPoints = 10, MaximumHitPoints = 10, Movement = 6,
        };
        var graphics = Graphics();
        var screen = new PoolBattleScreen(graphics, new CanvasText(new byte[CanvasText.GlyphCount * 8]));
        var canvas = new IndexedCanvas(320, 200);
        screen.Show(
            canvas, new BattleEvent([member], [new EncounterGroup([monster], 1)], 2, 50, 0, 0),
            new PoolBattleGround(null, LandBlock: 1), MapFacing.North, new BaseItemTable([]), new SystemRandom(new Random(1)), 1);
        var fallen = screen.Fight!.Creatures.Single(creature => creature.Member == member);
        screen.Fight.Map.CreatureDowned(fallen);

        // A tile set in which each tile is its own number.
        var tiles = Enumerable.Range(0, CombatTileSet.Count)
            .Select(number => Enumerable.Repeat((byte)number, 24 * 24).ToArray()).ToList();
        // The body tile's first pixel is its background; the rest of it is the body.
        tiles[39][0] = 200;
        var arena = new IndexedCanvas(320, 200);
        new PoolCombatView(graphics.CombatArt).Show(arena, screen.Fight, tiles, _ => [], () => { });

        Assert.Contains((byte)39, arena.Pixels.ToArray());
        // DECIDED (user, 2026-12-30): the covered ground shows through the background.
        Assert.DoesNotContain((byte)200, arena.Pixels.ToArray());
    }

    // OVL13.PAS:1318: Cast in a fight picks on the full-screen list, and Escape gives the turn's menu back.
    [Fact]
    public void CastInAFightOpensTheSpellList()
    {
        var member = new PoolOfRadiance.Core.Characters.PoolCharacter
        {
            Name = "ONE", CombatSize = 1, CurrentHitPoints = 10, MaximumHitPoints = 10, Movement = 12,
            Classes = PoolOfRadiance.Core.Characters.ClassCombination.Cleric,
        };
        member.MemorizedSpells[0] = new(1, false);
        var monster = new PoolOfRadiance.Core.Characters.PoolCharacter
        {
            Name = "ORC", Side = 1, CombatSize = 1, CurrentHitPoints = 10, MaximumHitPoints = 10, Movement = 6,
        };
        var screen = new PoolBattleScreen(Graphics(), new CanvasText(new byte[CanvasText.GlyphCount * 8]));
        var canvas = new IndexedCanvas(320, 200);
        screen.Show(
            canvas, new BattleEvent([member], [new EncounterGroup([monster], 1)], 2, 50, 0, 0),
            new PoolBattleGround(null, LandBlock: 1), MapFacing.North, new BaseItemTable([]), new SystemRandom(new Random(1)), 1);
        void Run()
        {
            for (var tick = 0; tick < 500 && !screen.Waiting; tick++)
            {
                screen.Advance(canvas, 100);
            }
        }
        Run();

        screen.PressKey(canvas, 'C', false);
        screen.Advance(canvas, 100);
        Assert.True(screen.SpellListShown);

        screen.PressKey(canvas, (char)27, false);
        screen.Advance(canvas, 100);
        Run();

        Assert.False(screen.SpellListShown);
        Assert.True(screen.Waiting);
        Assert.Contains(member.MemorizedSpells, held => held.Spell == 1);
    }

    // OVL13.PAS:2106-2110: Alt-X wins the fight only with the cheat turned on, in the port by developer mode.
    [Theory]
    [InlineData(false, 10)]
    [InlineData(true, 0)]
    public void AltXWinsAFightOnlyInDeveloperMode(bool developer, int orcHitPointsInPlay)
    {
        var member = new PoolOfRadiance.Core.Characters.PoolCharacter
        {
            Name = "ONE", CombatSize = 1, CurrentHitPoints = 10, MaximumHitPoints = 10, Movement = 12,
        };
        var monster = new PoolOfRadiance.Core.Characters.PoolCharacter
        {
            Name = "ORC", Side = 1, CombatSize = 1, CurrentHitPoints = 10, MaximumHitPoints = 10, Movement = 6,
        };
        var screen = new PoolBattleScreen(Graphics(), new CanvasText(new byte[CanvasText.GlyphCount * 8]))
        {
            DeveloperUnlocked = developer,
        };
        var canvas = new IndexedCanvas(320, 200);
        screen.Show(
            canvas, new BattleEvent([member], [new EncounterGroup([monster], 1)], 2, 50, 0, 0),
            new PoolBattleGround(null, LandBlock: 1), MapFacing.North, new BaseItemTable([]), new SystemRandom(new Random(1)), 1);
        for (var tick = 0; tick < 500 && !screen.Waiting; tick++)
        {
            screen.Advance(canvas, 100);
        }

        screen.PressKey(canvas, (char)45, true);
        for (var tick = 0; tick < 100; tick++)
        {
            screen.Advance(canvas, 100);
        }

        Assert.Equal(orcHitPointsInPlay, ((ModernGoldBox.Core.Characters.IPartyMember)monster).InPlay ? monster.CurrentHitPoints : 0);
    }

    // OVL25.PAS:272-278: a digit is the keypad's scan code, so 1, 3, 7 and 9 step diagonally in the move menu
    // (OVL08.PAS:372-384), as they do in DKK (combat.pas:449-451).
    [Theory]
    [InlineData('7')]
    [InlineData('9')]
    [InlineData('1')]
    [InlineData('3')]
    public void ADigitStepsDiagonallyInTheMoveMenu(char digit)
    {
        var member = new PoolOfRadiance.Core.Characters.PoolCharacter
        {
            Name = "ONE", CombatSize = 1, CurrentHitPoints = 10, MaximumHitPoints = 10, Movement = 12,
        };
        var monster = new PoolOfRadiance.Core.Characters.PoolCharacter
        {
            Name = "ORC", Side = 1, CombatSize = 1, CurrentHitPoints = 10, MaximumHitPoints = 10, Movement = 6,
        };
        var screen = new PoolBattleScreen(Graphics(), new CanvasText(new byte[CanvasText.GlyphCount * 8]));
        var canvas = new IndexedCanvas(320, 200);
        screen.Show(
            canvas, new BattleEvent([member], [new EncounterGroup([monster], 1)], 2, 50, 0, 0),
            new PoolBattleGround(null, LandBlock: 1), MapFacing.North, new BaseItemTable([]), new SystemRandom(new Random(1)), 1);
        void Run()
        {
            for (var tick = 0; tick < 500 && !screen.Waiting; tick++)
            {
                screen.Advance(canvas, 100);
            }
        }
        Run();
        var mover = screen.Fight!.Creatures.Single(creature => creature.Member == member);
        screen.PressKey(canvas, 'M', false);
        screen.Advance(canvas, 100);
        Run();
        var before = mover.Movement;

        screen.PressKey(canvas, digit, false);
        screen.Advance(canvas, 100);
        Run();

        Assert.True(mover.Movement < before);
    }

    internal static PoolOfRadianceGraphics Graphics()
    {
        // Two one-set wall blocks: 0 and 1. Cell 0 holds symbol 44, cell 1 symbol 46.
        var wall = new byte[WallDefCodec.EntryLength];
        wall[0] = 44;
        wall[1] = 46;
        // The ending's stills (blocks 1 and 3 to 6) and its two-frame animations (2, 7 and 8), each one cell.
        byte[] frame = [1, 0, 0, 0, 1, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0];
        byte[] animation = [2, .. frame, .. frame];
        var files = new Dictionary<string, byte[]>
        {
            ["FINAL3.DAX"] = Archive([(1, Symbols(1)), (2, animation), (3, Symbols(1)), (4, Symbols(1)), (5, Symbols(1)),
                (6, Symbols(1)), (7, animation), (8, animation)]),
            ["8X8D1.DAX"] = Archive((0xCA, Symbols(31)), (0xCB, Symbols(45))),
            ["8X8D3.DAX"] = Archive((0, Symbols(70)), (1, Symbols(70))),
            ["WALLDEF3.DAX"] = Archive((0, wall), (1, wall)),
            // Portraits of one cell, every block the tables name.
            ["HEAD3.DAX"] = Portraits(Enumerable.Range(1, PortraitRules.HeadCount).Select(PortraitHead)),
            ["BODY3.DAX"] = Portraits(Enumerable.Range(1, PortraitRules.BodyCount).Select(PortraitBody)),
        };
        // The map's tiles and the party's marker, 24 pixels square.
        files["SQRPACI.DAX"] = Archive((1, Squares(128)), (2, Squares(128)));
        files["BACPAC.DAX"] = Archive((1, Squares(40)));
        files["ICON.DAX"] = Archive([.. new[] { 0, 1, 2, 128, 129, 130 }.Select(block => (block, Squares(1)))]);
        files["SPRIT3.DAX"] = Archive((1, Squares(1)));
        // A fight's ground tiles, and no effect pictures.
        files["WILDCOM.DAX"] = Archive((1, Squares(34)));
        files["RANDCOM.DAX"] = Archive((1, Squares(6)));
        var graphics = new PoolOfRadianceGraphics(name => files[name]);
        // Slots 2 and 3 full too, so that every bank is there to read.
        graphics.LoadWallSet(3, 0, 2);
        graphics.LoadWallSet(3, 0, 3);
        return graphics;
    }

    // A picture one cell wide and high whose frame n is filled with color n modulo 16.
    private static byte PortraitHead(int head) => PortraitRules.HeadBlock((byte)head);

    private static byte PortraitBody(int body) => PortraitRules.BodyBlock((byte)body);

    private static byte[] Portraits(IEnumerable<byte> blocks) =>
        Archive([.. blocks.Select(block => ((int)block, Symbols(1)))]);

    private static byte[] Squares(int count) =>
        [24, 0, 3, 0, 0, 0, 0, 0, (byte)count, .. new byte[8], .. new byte[count * 24 * 12]];

    private static byte[] Symbols(int count)
    {
        var data = new List<byte> { 8, 0, 1, 0, 0, 0, 0, 0, (byte)count };
        data.AddRange(new byte[8]);
        for (var frame = 0; frame < count; frame++)
        {
            data.AddRange(Enumerable.Repeat((byte)((frame % 16) * 0x11), 32));
        }
        return [.. data];
    }

    private static byte[] Archive(params (int Id, byte[] Data)[] entries)
    {
        var payloads = entries.Select(entry => entry.Data.Chunk(127)
            .SelectMany(chunk => chunk.Prepend((byte)(chunk.Length - 1))).ToArray()).ToArray();
        using var archive = new MemoryStream();
        using var writer = new BinaryWriter(archive);
        writer.Write((ushort)(entries.Length * DaxArchiveCodec.EntrySize));
        var position = 0u;
        for (var index = 0; index < entries.Length; index++)
        {
            writer.Write((byte)entries[index].Id);
            writer.Write(position);
            writer.Write((ushort)entries[index].Data.Length);
            writer.Write((ushort)payloads[index].Length);
            position += (uint)payloads[index].Length;
        }
        foreach (var payload in payloads)
        {
            writer.Write(payload);
        }
        return archive.ToArray();
    }
}
