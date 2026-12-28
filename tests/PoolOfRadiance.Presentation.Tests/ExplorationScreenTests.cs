using ModernGoldBox.Formats;
using ModernGoldBox.Presentation;
using PoolOfRadiance.Core.Characters;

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

    private static ExplorationScreen Screen() => new(
        Graphics(),
        new CanvasText(new byte[CanvasText.GlyphCount * 8]),
        new GeoMapCodec().Read(new byte[GeoMapCodec.SerializedLength]),
        [new PoolOfRadiance.Core.Characters.PoolCharacter { Name = "ONE", CurrentHitPoints = 10 }],
        new PoolOfRadiance.Core.Exploration.PartyExploration((_, _, _) => 1));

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
