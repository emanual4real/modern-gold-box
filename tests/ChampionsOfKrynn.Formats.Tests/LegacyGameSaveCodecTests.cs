using System.Text;
using ChampionsOfKrynn.Formats.Saves;

namespace ChampionsOfKrynn.Formats.Tests;

public sealed class LegacyGameSaveCodecTests
{
    [Fact]
    public void RoundTripsSourceFixedLayoutAndOpaqueBytes()
    {
        // saveload.pas:658-672 and types.pas:464-613 define the fixed
        // disk/zone/map/interface/wall/count/name sequence.
        var names = new byte[LegacyGameSave.CharacterNameTableLength];
        SetName(names, 0, "TANIS");
        SetName(names, 1, "GOLDMOON");
        names[3 * LegacyGameSave.CharacterNameLength + 20] = 0x9a;
        var save = new LegacyGameSave(
            3,
            Pattern(LegacyGameSave.Zone0Length, 0x11),
            Pattern(LegacyGameSave.Zone1Length, 0x22),
            Pattern(LegacyGameSave.Zone2Length, 0x33),
            new(-5, 12, 7, 4, 2),
            6,
            3,
            [new(-1, 2), new(17, 0), new(9, 2)],
            2,
            names);

        var data = new LegacyGameSaveCodec().Write(save);
        var decoded = new LegacyGameSaveCodec().Read(data);

        Assert.Equal(LegacyGameSaveCodec.PayloadLength, data.Length);
        Assert.Equal(save.CurrentDisk, decoded.CurrentDisk);
        Assert.Equal(save.Zone0, decoded.Zone0);
        Assert.Equal(save.Zone1, decoded.Zone1);
        Assert.Equal(save.Zone2, decoded.Zone2);
        Assert.Equal(save.MapState, decoded.MapState);
        Assert.Equal(
            save.PreviousLocationType,
            decoded.PreviousLocationType);
        Assert.Equal(save.InterfaceState, decoded.InterfaceState);
        Assert.Equal(save.WallSlots, decoded.WallSlots);
        Assert.Equal(save.CharacterCount, decoded.CharacterCount);
        Assert.Equal("TANIS", decoded.GetCharacterName(0));
        Assert.Equal("GOLDMOON", decoded.GetCharacterName(1));
        Assert.Equal(names, decoded.CharacterNameTable);
        Assert.Equal(data, new LegacyGameSaveCodec().Write(decoded));
    }

    [Fact]
    public void RejectsTruncatedPayload()
    {
        var save = CreateSave();
        var data = new LegacyGameSaveCodec().Write(save);

        Assert.Throws<InvalidDataException>(
            () => new LegacyGameSaveCodec().Read(
                data.AsSpan(0, data.Length - 1)));
    }

    [Fact]
    public void RejectsInvalidPartyCount()
    {
        var data = new LegacyGameSaveCodec().Write(CreateSave());
        data[5140] = 9;

        Assert.Throws<InvalidDataException>(
            () => new LegacyGameSaveCodec().Read(data));
    }

    [Fact]
    public void RejectsMalformedActivePascalString()
    {
        var save = CreateSave();
        save.CharacterNameTable[0] = 41;

        Assert.Throws<InvalidDataException>(
            () => new LegacyGameSaveCodec().Write(save));
        var data = new LegacyGameSaveCodec().Write(
            CreateSave());
        data[5141] = 41;
        Assert.Throws<InvalidDataException>(
            () => new LegacyGameSaveCodec().Read(data));
    }

    [Fact]
    public void RejectsWrongOpaqueFieldLengths()
    {
        var save = CreateSave();
        var invalid = save with
        {
            Zone0 = new byte[LegacyGameSave.Zone0Length - 1],
        };

        Assert.Throws<ArgumentException>(
            () => new LegacyGameSaveCodec().Write(invalid));
    }

    private static LegacyGameSave CreateSave()
    {
        var names = new byte[LegacyGameSave.CharacterNameTableLength];
        SetName(names, 0, "PARTY");
        return new(
            0,
            new byte[LegacyGameSave.Zone0Length],
            new byte[LegacyGameSave.Zone1Length],
            new byte[LegacyGameSave.Zone2Length],
            new(0, 0, 0, 0, 0),
            0,
            0,
            [new(0, 0), new(0, 0), new(0, 0)],
            1,
            names);
    }

    private static byte[] Pattern(int length, byte value)
    {
        var data = new byte[length];
        Array.Fill(data, value);
        return data;
    }

    private static void SetName(
        byte[] table,
        int index,
        string name)
    {
        var bytes = Encoding.ASCII.GetBytes(name);
        var offset = index * LegacyGameSave.CharacterNameLength;
        table[offset] = checked((byte)bytes.Length);
        bytes.CopyTo(table.AsSpan(offset + 1));
    }
}
