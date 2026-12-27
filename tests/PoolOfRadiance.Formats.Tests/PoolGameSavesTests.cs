using PoolOfRadiance.Core.Characters;
using PoolOfRadiance.Formats.Characters;
using PoolOfRadiance.Formats.Saves;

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
