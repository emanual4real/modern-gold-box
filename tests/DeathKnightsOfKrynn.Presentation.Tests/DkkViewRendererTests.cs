using DeathKnightsOfKrynn.Presentation;
using ModernGoldBox.Formats;
using ModernGoldBox.Presentation;

namespace DeathKnightsOfKrynn.Presentation.Tests;

public sealed class DkkViewRendererTests
{
    // border.pas:DrawWindowFrame, line 66-68: the side columns are symbol 263,
    // the 8th symbol of set 4. Each symbol of the test set is its own number.
    [Fact]
    public void TheFrameSidesAreSymbol263()
    {
        var canvas = new IndexedCanvas(320, 200);

        new DkkFrames(Graphics()).DrawViewFrame(canvas, [0, 0, 0]);

        Assert.Equal(8, canvas[0, 8]);
        Assert.Equal(8, canvas[319, 8]);
    }

    // border.pas:DrawViewFrame, line 73: the view's corners are symbols 256-259.
    [Fact]
    public void TheViewBoxHasItsCorners()
    {
        var canvas = new IndexedCanvas(320, 200);

        new DkkFrames(Graphics()).DrawViewFrame(canvas, [0, 0, 0]);

        Assert.Equal(1, canvas[16, 16]);
        Assert.Equal(2, canvas[112, 16]);
        Assert.Equal(3, canvas[16, 112]);
        Assert.Equal(4, canvas[112, 112]);
    }

    // view3d.pas:DrawBackdrop, lines 131-141: with event bit 7 clear the
    // sky-and-ground picture covers the bands; from hour 14 the evening sky
    // covers its upper half.
    [Theory]
    [InlineData(13, 6, 6)]
    [InlineData(14, 5, 6)]
    public void TheSkyPicturesCoverTheBands(int hour, int top, int bottom)
    {
        var canvas = new IndexedCanvas(320, 200);
        var scene = new DkkViewScene(
            new GeoMapCodec().Read(new byte[GeoMapCodec.SerializedLength]),
            0, 0, MapFacing.North, 0, 1, 1, hour, [0, 0, 0], 1);

        new DkkViewRenderer().Draw(canvas, Graphics(), scene);

        Assert.Equal(top, canvas[24, 24]);
        Assert.Equal(bottom, canvas[24, 24 + 87]);
    }

    internal static DkkGraphics Graphics()
    {
        var files = new Dictionary<string, byte[]>
        {
            // Symbol n of set 4 is 8x8 pixels of color n + 1 (symbol 256 is color 1).
            ["8X8D1.DAX"] = Archive((202, Picture(8, 1, 45, frame => (byte)(frame + 1))))!,
            ["SKYGRND.DAX"] = Archive(
                (1, Picture(44, 11, 1, _ => 5)),
                (2, Picture(88, 11, 1, _ => 6))),
        };
        var graphics = new DkkGraphics(name => files[name]);
        graphics.LoadStartupPictures();
        return graphics;
    }

    // A picture of cells x height with frames filled by a color per frame.
    internal static byte[] Picture(int height, int width, int frames, Func<int, byte> color)
    {
        var data = new List<byte> { (byte)height, 0, (byte)width, 0, 0, 0, 0, 0, (byte)frames };
        data.AddRange(new byte[8]);
        for (var frame = 0; frame < frames; frame++)
        {
            var packed = (byte)(color(frame) << 4 | color(frame));
            data.AddRange(Enumerable.Repeat(packed, height * width * 4));
        }
        return [.. data];
    }

    internal static byte[] Archive(params (byte Id, byte[] Decoded)[] entries) =>
        Archive(entries.Select(entry => ((int)entry.Id, entry.Decoded)).ToArray());

    internal static byte[] Archive(params (int Id, byte[] Decoded)[] entries)
    {
        var payloads = entries.Select(entry => Literal(entry.Decoded)).ToArray();
        using var archive = new MemoryStream();
        using var writer = new BinaryWriter(archive);
        writer.Write((ushort)(entries.Length * DaxArchiveCodec.EntrySize));
        var position = 0u;
        for (var index = 0; index < entries.Length; index++)
        {
            writer.Write((byte)entries[index].Id);
            writer.Write(position);
            writer.Write((ushort)entries[index].Decoded.Length);
            writer.Write((ushort)payloads[index].Length);
            position += (uint)payloads[index].Length;
        }
        foreach (var payload in payloads)
        {
            writer.Write(payload);
        }
        return archive.ToArray();
    }

    // The archive's run-length coding: a count byte, then that many bytes plus one.
    private static byte[] Literal(byte[] decoded)
    {
        var payload = new List<byte>();
        for (var offset = 0; offset < decoded.Length;)
        {
            var count = Math.Min(127, decoded.Length - offset);
            payload.Add((byte)(count - 1));
            payload.AddRange(decoded.AsSpan(offset, count).ToArray());
            offset += count;
        }
        return [.. payload];
    }
}
