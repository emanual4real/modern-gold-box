using Krynn.Core.Characters;
using ChampionsOfKrynn.Formats.Maps;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using ChampionsOfKrynn.Formats.Saves;
using ChampionsOfKrynn.Formats.World;
using ModernGoldBox.Formats;

namespace ChampionsOfKrynn.Formats.Tests;

/// <summary>
/// The JSON slot save of the world. Pascal sources: the load rule is
/// saveload.pas:711-712; the stored words are named in KrynnWorldLayout.
/// </summary>
public sealed class KrynnWorldSaveTests
{
    private static KrynnSaveFile Wrap(KrynnWorldSave world)
    {
        var character = new ChampionsOfKrynn.Core.Characters.Character(
            new(new(1), "Tika", Krynn.Core.Characters.Race.Human,
                ChampionsOfKrynn.Core.Characters.CharacterClass.Fighter, 0, 0),
            new(), new()) { CurrentHitPoints = 8, MaximumHitPoints = 8 };
        return new(
            world,
            new(1, 0, 0,
            [
                new(1, new ChampionsOfKrynn.Formats.Characters.KrynnCharacterSaveMapper()
                    .ToSave(character)),
            ]));
    }

    private static KrynnWorldState CreateWorld()
    {
        var zone0 = Pattern(KrynnWorldLayout.Zone0Length, 3);
        var zone1 = Pattern(KrynnWorldLayout.Zone1Length, 5);
        var zone2 = Pattern(KrynnWorldLayout.Zone2Length, 7);
        var world = new KrynnWorldState(
            zone0,
            zone1,
            zone2,
            currentDisk: 2,
            mapX: -3,
            mapY: 9,
            facing: 6,
            wallAhead: 4,
            mapEvent: 0xC1,
            previousLocationType: 4,
            interfaceState: 7,
            wallIds: [11, 22, 33],
            wallSlots: [1, 2, 3]);
        world.SetGameDelay(7);
        world.SetPicturesEnabled(true);
        world.SetAnimationsEnabled(false);
        world.SetTopJunctionCounter(0, 3);
        world.SetTopJunctionCounter(1, 1);
        world.SetTopJunctionCounter(2, 5);
        return world;
    }

    [Fact]
    public void RoundTripsTheExploredCellsOfEachMap()
    {
        var world = CreateWorld();
        world.ExploredCells.Mark(32, 0, 0);
        world.ExploredCells.Mark(32, 15, 15);
        world.ExploredCells.Mark(7, 3, 4);
        world.ExploredCells.RevealDoor(32, 15, 15, MapFacing.West);
        var codec = new KrynnSaveFileCodec();

        var restored = KrynnWorldSaveMapper.ToWorld(
            codec.Read(codec.Write(
                Wrap(KrynnWorldSaveMapper.FromWorld(world)))).World);

        Assert.Equal([7, 32], restored.ExploredCells.MapIds);
        Assert.True(restored.ExploredCells.Contains(32, 0, 0));
        Assert.True(restored.ExploredCells.Contains(32, 15, 15));
        Assert.True(restored.ExploredCells.Contains(7, 3, 4));
        Assert.False(restored.ExploredCells.Contains(7, 4, 3));
        Assert.True(restored.ExploredCells.IsDoorRevealed(32, 15, 15, MapFacing.West));
        Assert.False(restored.ExploredCells.IsDoorRevealed(32, 15, 15, MapFacing.North));
    }

    [Fact]
    public void RoundTripsEveryNamedValueAndEveryZoneByte()
    {
        var world = CreateWorld();
        var codec = new KrynnSaveFileCodec();

        var data = codec.Write(
            Wrap(KrynnWorldSaveMapper.FromWorld(world)));
        var restored = KrynnWorldSaveMapper.ToWorld(
            codec.Read(data).World);

        Assert.Equal(world.CurrentDisk, restored.CurrentDisk);
        Assert.Equal(world.MapX, restored.MapX);
        Assert.Equal(world.MapY, restored.MapY);
        Assert.Equal(world.Facing, restored.Facing);
        Assert.Equal(world.WallAhead, restored.WallAhead);
        Assert.Equal(world.MapEvent, restored.MapEvent);
        Assert.Equal(world.WallIds.ToArray(), restored.WallIds.ToArray());
        Assert.Equal(world.WallSlots.ToArray(), restored.WallSlots.ToArray());
        Assert.Equal(7, restored.GameDelay);
        Assert.True(restored.PicturesEnabled);
        Assert.False(restored.AnimationsEnabled);
        Assert.Equal(3, restored.TopJunctionCounter(0));
        Assert.Equal(1, restored.TopJunctionCounter(1));
        Assert.Equal(5, restored.TopJunctionCounter(2));
        Assert.Equal(world.Zone0.ToArray(), restored.Zone0.ToArray());
        Assert.Equal(world.Zone1.ToArray(), restored.Zone1.ToArray());
        Assert.Equal(world.Zone2.ToArray(), restored.Zone2.ToArray());
    }

    [Fact]
    public void LoadKeepsTheSavedInterfaceStateAsThePreviousLocation()
    {
        // saveload.pas:711-712.
        var restored = KrynnWorldSaveMapper.ToWorld(
            KrynnWorldSaveMapper.FromWorld(CreateWorld()));

        Assert.Equal(7, restored.PreviousLocationType);
        Assert.Equal(0, restored.InterfaceState);
        Assert.True(restored.IsRestored);
    }

    [Fact]
    public void NamedFieldsSetTheZoneWordsTheyStandFor()
    {
        var save = KrynnWorldSaveMapper.FromWorld(CreateWorld());
        // The zone bytes say something else; the named fields win.
        var zone0 = save.Zone0.ToArray();
        zone0[KrynnWorldLayout.Zone0.GameDelay] = 2;
        zone0[KrynnWorldLayout.Zone0.DisplayOptions] = 0;
        zone0[KrynnWorldLayout.Zone0.TopJunctionCounter] = 8;

        var restored = KrynnWorldSaveMapper.ToWorld(
            save with { Zone0 = zone0 });

        Assert.Equal(7, restored.GameDelay);
        Assert.Equal(7, restored.Zone0[KrynnWorldLayout.Zone0.GameDelay]);
        Assert.True(restored.PicturesEnabled);
        Assert.False(restored.AnimationsEnabled);
        Assert.Equal(3, restored.TopJunctionCounter(0));
        Assert.Equal(3, restored.Zone0[KrynnWorldLayout.Zone0.TopJunctionCounter]);
    }

    [Fact]
    public void DisplayOptionSettersKeepTheWordsOtherBits()
    {
        var world = new KrynnWorldState();
        world.Zone0Storage.Span[KrynnWorldLayout.Zone0.DisplayOptions] = 0x0C;

        world.SetPicturesEnabled(true);
        world.SetAnimationsEnabled(true);
        Assert.Equal(0x0F, world.Zone0[KrynnWorldLayout.Zone0.DisplayOptions]);
        world.SetPicturesEnabled(false);

        Assert.Equal(0x0D, world.Zone0[KrynnWorldLayout.Zone0.DisplayOptions]);
        Assert.False(world.PicturesEnabled);
        Assert.True(world.AnimationsEnabled);
    }

    [Fact]
    public void FileHoldsTheHeaderFirstAndNamedFields()
    {
        var data = new KrynnSaveFileCodec().Write(
            Wrap(KrynnWorldSaveMapper.FromWorld(CreateWorld())));

        var root = JsonNode.Parse(data)!.AsObject();
        Assert.Equal(
            ["format", "version", "game", "world", "party"],
            root.Select(pair => pair.Key).ToArray());
        Assert.Equal("modern-gold-box.save", (string?)root["format"]);
        Assert.Equal("champions-of-krynn", (string?)root["game"]);
        var world = root["world"]!.AsObject();
        Assert.Equal(
            [
                "currentDisk", "map", "interfaceState", "wallSlots", "gameDelay",
                "picturesEnabled", "animationsEnabled", "topJunctionCounters",
                "zone0", "zone1", "zone2", "exploredMaps",
            ],
            world.Select(pair => pair.Key).ToArray());
        Assert.Equal(7, (int?)world["gameDelay"]);
    }

    [Fact]
    public void RejectsAFileOfAnotherGameOrVersion()
    {
        var codec = new KrynnSaveFileCodec();
        var text = Encoding.UTF8.GetString(codec.Write(
            Wrap(KrynnWorldSaveMapper.FromWorld(CreateWorld()))));

        Assert.Throws<InvalidDataException>(() => codec.Read(
            Encoding.UTF8.GetBytes(text.Replace(
                "champions-of-krynn",
                "death-knights-of-krynn"))));
        Assert.Throws<InvalidDataException>(() => codec.Read(
            Encoding.UTF8.GetBytes(text.Replace(
                "\"version\": 2",
                "\"version\": 3"))));
    }

    [Theory]
    [InlineData("zone0Short")]
    [InlineData("zone1Short")]
    [InlineData("zone2Long")]
    [InlineData("twoWallSlots")]
    [InlineData("twoCounters")]
    [InlineData("delay10")]
    public void RejectsAWorldThatIsOutOfRange(string defect)
    {
        var save = KrynnWorldSaveMapper.FromWorld(CreateWorld());
        var bad = defect switch
        {
            "zone0Short" => save with { Zone0 = save.Zone0[..^1] },
            "zone1Short" => save with { Zone1 = save.Zone1[..^1] },
            "zone2Long" => save with { Zone2 = [.. save.Zone2, 0] },
            "twoWallSlots" => save with { WallSlots = save.WallSlots.Take(2).ToArray() },
            "twoCounters" => save with { TopJunctionCounters = save.TopJunctionCounters.Take(2).ToArray() },
            _ => save with { GameDelay = 10 },
        };

        Assert.Throws<InvalidDataException>(() =>
            KrynnWorldSaveMapper.ToWorld(bad));
        Assert.Throws<InvalidDataException>(() =>
            new KrynnSaveFileCodec().Write(Wrap(bad)));
    }

    [Fact]
    public void RejectsAFileWithNoWorldOrWithAWrongZoneEncoding()
    {
        var codec = new KrynnSaveFileCodec();
        var header = "{\"format\":\"modern-gold-box.save\",\"version\":1," +
            "\"game\":\"champions-of-krynn\"";

        Assert.Throws<InvalidDataException>(() =>
            codec.Read(Encoding.UTF8.GetBytes(header + "}")));
        Assert.Throws<InvalidDataException>(() =>
            codec.Read(Encoding.UTF8.GetBytes(
                header + ",\"world\":{\"zone0\":\"!!\"}}")));
    }

    private static byte[] Pattern(int length, int step) =>
        Enumerable.Range(0, length)
            .Select(index => unchecked((byte)(index * step + 1)))
            .ToArray();
}
