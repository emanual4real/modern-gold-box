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

    [Fact]
    public void ACommandNotPortedSaysSoForASecond()
    {
        var canvas = new IndexedCanvas(320, 200);
        var screen = Screen();
        screen.Draw(canvas);

        screen.PressKey(canvas, 'C', extended: false);
        Assert.Equal("Not ported yet.", screen.Message);
        screen.Advance(canvas, 1000);

        Assert.Null(screen.Message);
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
        // Command 56 with screen 8, the ending.
        var screen = Screen(Scripts(step: [56, 0, 8, 0x00], search: [0x00], setUp: [0x00]));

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

    private static byte[] SaveColumn(int address) => [0x09, 1, 0x4B, 0xC0, 1, (byte)address, (byte)(address >> 8)];

    // A two-byte prefix, the five header addresses, then the code of the step, search and setup entries.
    private static PoolScriptMachine Scripts(byte[] step, byte[] search, byte[] setUp)
    {
        var start = 0x9914;
        byte[] Entry(int address) => [0, 2, (byte)address, (byte)(address >> 8)];
        var scripts = new PoolScriptMachine(new SystemRandom());
        scripts.Load(
        [
            0, 0,
            .. Entry(start), .. Entry(start + step.Length), .. Entry(start), .. Entry(start),
            .. Entry(start + step.Length + search.Length),
            .. step, .. search, .. setUp,
        ]);
        return scripts;
    }

    private static ExplorationScreen Screen(PoolScriptMachine? scripts = null) => new(
        Graphics(),
        new CanvasText(new byte[CanvasText.GlyphCount * 8]),
        new GeoMapCodec().Read(new byte[GeoMapCodec.SerializedLength]),
        [new PoolOfRadiance.Core.Characters.PoolCharacter { Name = "ONE", CurrentHitPoints = 10 }],
        new PoolOfRadiance.Core.Exploration.PartyExploration((_, _, _) => 1),
        scripts);

    internal static PoolOfRadianceGraphics Graphics()
    {
        // Two one-set wall blocks: 0 and 1. Cell 0 holds symbol 44, cell 1 symbol 46.
        var wall = new byte[WallDefCodec.EntryLength];
        wall[0] = 44;
        wall[1] = 46;
        var files = new Dictionary<string, byte[]>
        {
            ["8X8D1.DAX"] = Archive((0xCA, Symbols(31)), (0xCB, Symbols(45))),
            ["8X8D3.DAX"] = Archive((0, Symbols(70)), (1, Symbols(70))),
            ["WALLDEF3.DAX"] = Archive((0, wall), (1, wall)),
            // Portraits of one cell, every block the tables name.
            ["HEAD3.DAX"] = Portraits(Enumerable.Range(1, PortraitRules.HeadCount).Select(PortraitHead)),
            ["BODY3.DAX"] = Portraits(Enumerable.Range(1, PortraitRules.BodyCount).Select(PortraitBody)),
        };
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
