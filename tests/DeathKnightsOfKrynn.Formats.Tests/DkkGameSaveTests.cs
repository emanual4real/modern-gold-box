using ModernGoldBox.Scripting;
using ModernGoldBox.Import;
using ChampionsOfKrynn.Formats.Characters;
using DeathKnightsOfKrynn.Formats.Characters;
using DeathKnightsOfKrynn.Formats.Import;
using DeathKnightsOfKrynn.Formats.Saves;
using DeathKnightsOfKrynn.Formats.Scripting;
using ModernGoldBox.Formats;

namespace DeathKnightsOfKrynn.Formats.Tests;

public sealed class DkkGameSaveTests : IDisposable
{
    private readonly string root = Directory.CreateTempSubdirectory().FullName;

    public void Dispose() => Directory.Delete(root, recursive: true);

    [Fact]
    public void ASaveRoundTripsWithItsPartyAndZones()
    {
        var party = new ChampionsCharacterImporter().ImportCharacter(ChampionsCharacterImporterTests.Source()).Character;
        var zone0 = new byte[0x400];
        zone0[0xC5] = 36;
        var save = new DkkGameSave(
            1, 36, 6, 9, MapFacing.South, 131, 10,
            [new WallSetLoad(0, 1)], zone0, new byte[0x400], new byte[0x200], [party], 1234, 0, 7);

        var read = new DkkGameSaveCodec().Read(new DkkGameSaveCodec().Write(save));

        Assert.Equal((36, 6, 9, MapFacing.South), (read.ScriptId, read.X, read.Y, read.Facing));
        Assert.Equal(36, read.Zone0[0xC5]);
        Assert.Equal([new WallSetLoad(0, 1)], read.WallSets);
        Assert.Equal("Tas", Assert.Single(read.Party).Identity.Name);
        Assert.Equal(1234, read.VaultFunds);
        Assert.Equal((0, (byte)7), (read.CurrentIndex, read.TextDelay));
    }

    // The area map's explored cells and known secret doors (user, 2027-01-01).
    [Fact]
    public void ExploredCellsRoundTrip()
    {
        var explored = new ExploredCells();
        explored.Mark(36, 6, 9);
        explored.RevealDoor(36, 6, 9, MapFacing.East);
        var save = new DkkGameSave(
            1, 36, 6, 9, MapFacing.South, 0, 0, [], new byte[0x400], new byte[0x400], new byte[0x200], [], 0, -1,
            Explored: [new(36, explored.Export(36), explored.ExportDoors(36))]);

        var map = Assert.Single(new DkkGameSaveCodec().Read(new DkkGameSaveCodec().Write(save)).Explored!);

        var read = new ExploredCells();
        read.Import(map.MapId, map.Cells);
        read.ImportDoors(map.MapId, map.Doors);
        Assert.True(read.Contains(36, 6, 9));
        Assert.True(read.IsDoorRevealed(36, 6, 9, MapFacing.East));
    }

    [Fact]
    public void ACurrentMemberOutsideThePartyIsRefused()
    {
        var save = new DkkGameSave(
            1, 36, 6, 9, MapFacing.South, 0, 0, [], new byte[0x400], new byte[0x400], new byte[0x200], [], 0, 3);

        Assert.Throws<InvalidDataException>(() => new DkkGameSaveCodec().Write(save));
    }

    [Fact]
    public void ASaveWithAShortZoneIsRefused()
    {
        var save = new DkkGameSave(
            1, 36, 6, 9, MapFacing.South, 0, 0, [], new byte[10], new byte[0x400], new byte[0x200], [], 0);

        Assert.Throws<InvalidDataException>(() => new DkkGameSaveCodec().Write(save));
    }

    // The zones survive a save, and Resume puts the party back in its script and place.
    [Fact]
    public void ZonesAndPlaceComeBackThroughMemory()
    {
        var memory = new ScriptMemory();
        memory[0x4BC9] = 7;
        memory[0x7ED5] = 1;
        memory[0x7A10] = 9;
        var (zone0, zone1, zone2) = memory.SaveZones();

        var restored = new ScriptMemory();
        restored.LoadZones(zone0, zone1, zone2);

        Assert.Equal([7, 1, 9], [restored[0x4BC9], restored[0x7ED5], restored[0x7A10]]);
    }

    [Fact]
    public void ALoaderReadsAChampionsCharacterFileAndConvertsIt()
    {
        var file = Path.Combine(root, "tas.json");
        File.WriteAllBytes(file, new KrynnCharacterFileCodec().Write(ChampionsCharacterImporterTests.Source()));

        var party = new PartyFileLoader([new ChampionsPartyImporter()]).Load(file);

        Assert.Equal("Tas", Assert.Single(party.Members).Character.Identity.Name);
    }

    [Fact]
    public void ALoaderReadsAFolderOfCharactersOfBothGames()
    {
        var champions = ChampionsCharacterImporterTests.Source(name: "Tas");
        File.WriteAllBytes(Path.Combine(root, "a.json"), new KrynnCharacterFileCodec().Write(champions));
        var converted = new ChampionsCharacterImporter().ImportCharacter(
            ChampionsCharacterImporterTests.Source(name: "Caramon")).Character;
        File.WriteAllBytes(Path.Combine(root, "b.json"), new DeathKnightsCharacterFileCodec().Write(converted));

        var party = new PartyFileLoader([new ChampionsPartyImporter()]).Load(root);

        Assert.Equal(["Tas", "Caramon"], party.Members.Select(member => member.Character.Identity.Name));
    }

    [Fact]
    public void ALoaderRefusesAFileOfNeitherGame()
    {
        var file = Path.Combine(root, "other.json");
        File.WriteAllText(file, "{\"format\":\"x\",\"game\":\"y\"}");

        Assert.Throws<InvalidDataException>(() => new PartyFileLoader([new ChampionsPartyImporter()]).Load(file));
    }
}
