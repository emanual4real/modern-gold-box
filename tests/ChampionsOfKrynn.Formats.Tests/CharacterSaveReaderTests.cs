using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Formats.Characters;

namespace ChampionsOfKrynn.Formats.Tests;

/// <summary>The roster reader: NAME.cok-character.json files.</summary>
public sealed class CharacterSaveReaderTests : IDisposable
{
    private readonly string directory =
        Path.Combine(Path.GetTempPath(), $"cok-load-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(directory))
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void DiscoversAndLoadsSavedCharacter()
    {
        var character = CreateCharacter();
        character.AddItem(new(
            new(7),
            "Synthetic sword",
            KnownItemTypes.Hoopak,
            new StandardItemData(0, 0, 0)));
        new CreatedCharacterSaveService(directory).Save(character, "hero");
        var reader = new CharacterSaveReader();

        Assert.Equal(["hero"], reader.Discover(directory));
        var loaded = reader.Read(directory, "hero", new(1), _ => new(7));

        Assert.Equal("Save test", loaded.Identity.Name);
        Assert.Single(loaded.Inventory);
        Assert.Equal(new ItemId(7), loaded.Inventory[0].Id);
    }

    [Fact]
    public void DiscoversOnlyCharacterFilesInOrder()
    {
        var saves = new CreatedCharacterSaveService(directory);
        saves.Save(CreateCharacter(), "zed");
        saves.Save(CreateCharacter(), "Amy");
        File.WriteAllText(Path.Combine(directory, "slotA.cok-save.json"), "{}");
        File.WriteAllText(Path.Combine(directory, "old.who"), "x");

        Assert.Equal(["Amy", "zed"], new CharacterSaveReader().Discover(directory));
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("{\"format\":\"modern-gold-box.character\",\"version\":99,\"game\":\"champions-of-krynn\"}")]
    [InlineData("{\"format\":\"modern-gold-box.save\",\"version\":1,\"game\":\"champions-of-krynn\"}")]
    public void RejectsAMalformedCharacterFile(string text)
    {
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, "broken.cok-character.json"), text);

        Assert.Throws<InvalidDataException>(() =>
            new CharacterSaveReader().Read(directory, "broken", new(1), _ => new(1)));
    }

    [Fact]
    public void RejectsAFileOverTheSizeLimit()
    {
        Directory.CreateDirectory(directory);
        File.WriteAllBytes(
            Path.Combine(directory, "huge.cok-character.json"),
            new byte[KrynnCharacterFileCodec.MaximumLength + 1]);

        Assert.Throws<InvalidDataException>(() =>
            new CharacterSaveReader().Read(directory, "huge", new(1), _ => new(1)));
    }

    [Fact]
    public void MissingFileOrDirectoryIsReported()
    {
        Assert.Empty(new CharacterSaveReader().Discover(directory));
        Assert.Throws<FileNotFoundException>(() =>
            new CharacterSaveReader().Read(directory, "nobody", new(1), _ => new(1)));
    }

    [Fact]
    public void LoadsAFileWhoseNameDiffersOnlyInCase()
    {
        new CreatedCharacterSaveService(directory).Save(CreateCharacter(), "hero");
        File.Move(
            Path.Combine(directory, "hero.cok-character.json"),
            Path.Combine(directory, "hero.COK-CHARACTER.JSON"));

        var loaded = new CharacterSaveReader().Read(directory, "HERO", new(1), _ => new(1));

        Assert.Equal("Save test", loaded.Identity.Name);
    }

    [Fact]
    public void RejectsDirectoryComponents()
    {
        Assert.Throws<ArgumentException>(() =>
            new CharacterSaveReader().Read(".", "../hero", new(1), _ => new(1)));
    }

    private static Character CreateCharacter() =>
        new(
            new CharacterIdentity(new(1), "Save test", Race.Human, CharacterClass.Fighter, 0, 0),
            new(),
            new());
}
