using ModernGoldBox.Formats;
using PoolOfRadiance.Core.Characters;
using PoolOfRadiance.Formats.Characters;
using PoolOfRadiance.Formats.Saves;
using PoolOfRadiance.Formats.Scripting;

namespace PoolOfRadiance.Formats.Tests;

// Expectations come from OVL17.PAS:593-790 (LoadGame and SaveGame).
public sealed class PoolGameSavesTests : IDisposable
{
    private readonly string directory = Directory.CreateTempSubdirectory("por-save-test-").FullName;

    public void Dispose() => Directory.Delete(directory, recursive: true);

    private static PoolCharacter Member(string name, byte tag)
    {
        var character = new PoolCharacter { Name = name, RandomTag = tag, Race = Race.Elf, Experience = 500 };
        character.ClassLevels[(int)CharacterClass.Thief] = 2;
        return character;
    }

    private static PoolGameSave Sample() =>
        new(3, 9, 4, true, [0, 5, 2, 13, 4, 1, 0], [Member("BORIN", 1), Member("ALIA", 2)]);

    [Fact]
    public void ASlotReadsBackAsWritten()
    {
        var saves = new PoolGameSaves(directory);
        saves.Save('C', Sample());

        Assert.Equal(['C'], saves.Existing());
        Assert.Equivalent(Sample(), saves.Load('C'), strict: true);
        Assert.Equivalent(Sample(), PoolGameSaves.Decode(PoolGameSaves.Encode(Sample())), strict: true);
    }

    // The port's area map remembers the squares walked (DECIDED, user, 2026-12-29).
    [Fact]
    public void TheExploredSquaresReadBack()
    {
        var cells = new byte[ExploredCells.MapLength];
        cells[3] = 5;
        var save = Sample() with { Explored = [new(7, cells)] };

        var loaded = PoolGameSaves.Decode(PoolGameSaves.Encode(save));

        Assert.Equivalent(save, loaded, strict: true);
        Assert.Throws<InvalidDataException>(() => PoolGameSaves.Decode(PoolGameSaves.Encode(
            save with { Explored = [new(7, new byte[1])] })));
    }

    // OVL17.PAS:770-786: the members are in the saved game, so their own files go; another character's file stays.
    [Fact]
    public void SavingAndLoadingRemoveTheMembersCharacterFiles()
    {
        var files = new PoolCharacterFiles(directory);
        files.Save(Member("BORIN", 1), overwrite: false);
        files.Save(Member("ALIA", 7), overwrite: false);

        var saves = new PoolGameSaves(directory);
        saves.Save('A', Sample());

        Assert.Equal(["ALIA"], files.List().Select(entry => entry.Character.Name));

        files.Save(Member("BORIN", 1), overwrite: false);
        saves.Load('A');

        Assert.Equal(["ALIA"], files.List().Select(entry => entry.Character.Name));
    }

    // OVL17.PAS:622-625 and 741-743: the three blocks and the script are saved with the game.
    [Fact]
    public void TheScriptsVariablesAndBytesReadBack()
    {
        var memory = new PoolScriptMemory();
        memory[0x4A00] = 7;
        memory[0x6E79] = 0x1234;
        memory[0x97FF] = 9;
        memory[0x9900] = 0x2B;
        var save = Sample() with { Script = memory.Snapshot() };

        var read = PoolGameSaves.Decode(PoolGameSaves.Encode(save));

        var restored = new PoolScriptMemory();
        restored.Restore(read.Script!);
        Assert.Equal((7, 0x1234, 9, 0x2B), (restored[0x4A00], restored[0x6E79], restored[0x97FF], restored[0x9900]));
    }

    [Fact]
    public void ACutShortScriptBlockIsRefused()
    {
        var state = new PoolScriptMemory().Snapshot();
        var save = Sample() with { Script = state with { Third = new ushort[1] } };

        Assert.Throws<InvalidDataException>(() => PoolGameSaves.Decode(PoolGameSaves.Encode(save)));
    }

    [Theory]
    [InlineData(16, 0, 0)]
    [InlineData(0, -1, 0)]
    [InlineData(0, 0, 3)]
    public void APlaceOffTheMapIsRefused(int column, int row, int facing)
    {
        var save = Sample() with { Column = column, Row = row, Facing = facing };

        Assert.Throws<InvalidDataException>(() => PoolGameSaves.Decode(PoolGameSaves.Encode(save)));
    }

    [Fact]
    public void AnEmptyPartyIsRefused()
    {
        var save = Sample() with { Party = [] };

        Assert.Throws<InvalidDataException>(() => PoolGameSaves.Decode(PoolGameSaves.Encode(save)));
    }
}
