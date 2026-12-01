using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Formats.Characters;

namespace ChampionsOfKrynn.Formats.Tests;

public sealed class CharacterSaveReaderTests
{
    [Fact]
    public void DiscoversAndLoadsSavedCharacter()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"cok-load-{Guid.NewGuid():N}");
        try
        {
            var character = CreateCharacter();
            character.AddItem(new(
                new(7),
                "Synthetic sword",
                KnownItemTypes.Hoopak,
                new StandardItemData(0, new(0), 0)));
            new CharacterSaveWriter().Write(character, Path.Combine(directory, "hero"));
            var reader = new CharacterSaveReader();

            Assert.Equal(["hero"], reader.Discover(directory));
            var loaded = reader.Read(directory, "hero", new(1), _ => new(7));

            Assert.Equal("Save test", loaded.Identity.Name);
            Assert.Single(loaded.Inventory);
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }

    [Fact]
    public void RejectsTruncatedCharacterRecord()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"cok-load-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            File.WriteAllBytes(
                Path.Combine(directory, "broken.who"),
                new byte[CharacterRecordCodec.SerializedLength - 1]);

            var error = Assert.Throws<InvalidDataException>(() =>
                new CharacterSaveReader().Read(directory, "broken", new(1), _ => new(1)));

            Assert.Contains("exactly", error.Message);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void MissingDirectoryDiscoversNoSaves()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"cok-missing-{Guid.NewGuid():N}");

        Assert.Empty(new CharacterSaveReader().Discover(directory));
    }

    [Fact]
    public void LoadsCaseInsensitiveDosExtensions()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"cok-load-{Guid.NewGuid():N}");
        try
        {
            new CharacterSaveWriter().Write(CreateCharacter(), Path.Combine(directory, "hero"));
            File.Move(Path.Combine(directory, "hero.who"), Path.Combine(directory, "hero.WHO"));
            File.Move(Path.Combine(directory, "hero.stf"), Path.Combine(directory, "hero.STF"));
            File.Move(Path.Combine(directory, "hero.sfx"), Path.Combine(directory, "hero.SFX"));

            var loaded = new CharacterSaveReader().Read(directory, "hero", new(1), _ => new(1));

            Assert.Equal("Save test", loaded.Identity.Name);
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }

    [Fact]
    public void RejectsDirectoryComponents()
    {
        Assert.Throws<ArgumentException>(() =>
            new CharacterSaveReader().Read(".", "../hero", new(1), _ => new(1)));
    }

    [Fact]
    public void RejectsMalformedModernSidecar()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"cok-load-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            File.WriteAllText(Path.Combine(directory, "hero.cok"), """{"Version":99}""");

            var error = Assert.Throws<InvalidDataException>(
                () => new CharacterSaveReader().ReadModernState(directory, "hero"));

            Assert.Contains("version", error.Message, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static Character CreateCharacter() =>
        new(
            new CharacterIdentity(new(1), "Save test", Race.Human, CharacterClass.Fighter, 0, 0),
            new(),
            new());
}
