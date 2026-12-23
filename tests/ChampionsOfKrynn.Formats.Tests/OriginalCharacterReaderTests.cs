using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Formats.Characters;
using ChampionsOfKrynn.Formats.Items;
using ChampionsOfKrynn.Formats.Magic;

namespace ChampionsOfKrynn.Formats.Tests;

/// <summary>
/// The reader of the original game's character files (.who, .stf, .sfx),
/// kept for importing original characters. The port no longer writes this
/// format, so the tests build the files from the record codecs.
/// </summary>
public sealed class OriginalCharacterReaderTests : IDisposable
{
    private readonly string directory =
        Path.Combine(Path.GetTempPath(), $"cok-original-{Guid.NewGuid():N}");

    public OriginalCharacterReaderTests() => Directory.CreateDirectory(directory);

    public void Dispose() => Directory.Delete(directory, recursive: true);

    [Fact]
    public void DiscoversAndLoadsAnOriginalCharacter()
    {
        var character = CreateCharacter();
        character.AddItem(new(
            new(7),
            "Synthetic sword",
            KnownItemTypes.Hoopak,
            new StandardItemData(0, 0, 0)));
        WriteOriginal(character, "hero", ".who", ".stf", ".sfx");
        var reader = new OriginalCharacterReader();

        Assert.Equal(["hero"], reader.Discover(directory));
        var loaded = reader.Read(directory, "hero", new(1), _ => new(7));

        Assert.Equal("Save test", loaded.Identity.Name);
        Assert.Equal("Synthetic sword", Assert.Single(loaded.Inventory).Name);
    }

    [Fact]
    public void RejectsTruncatedCharacterRecord()
    {
        File.WriteAllBytes(
            Path.Combine(directory, "broken.who"),
            new byte[CharacterRecordCodec.SerializedLength - 1]);

        var error = Assert.Throws<InvalidDataException>(() =>
            new OriginalCharacterReader().Read(directory, "broken", new(1), _ => new(1)));

        Assert.Contains("exactly", error.Message);
    }

    [Fact]
    public void LoadsCaseInsensitiveDosExtensions()
    {
        WriteOriginal(CreateCharacter(), "hero", ".WHO", ".STF", ".SFX");

        var loaded = new OriginalCharacterReader().Read(directory, "hero", new(1), _ => new(1));

        Assert.Equal("Save test", loaded.Identity.Name);
    }

    [Fact]
    public void MissingDirectoryDiscoversNothingAndComponentsAreRejected()
    {
        Assert.Empty(new OriginalCharacterReader().Discover(
            Path.Combine(directory, "missing")));
        Assert.Throws<ArgumentException>(() =>
            new OriginalCharacterReader().Read(".", "../hero", new(1), _ => new(1)));
    }

    private void WriteOriginal(
        Character character,
        string stem,
        string characterExtension,
        string itemExtension,
        string effectExtension)
    {
        var records = new CharacterSaveMapper().ToRecords(character);
        File.WriteAllBytes(
            Path.Combine(directory, stem + characterExtension),
            new CharacterRecordCodec().Write(records.Character));
        File.WriteAllBytes(
            Path.Combine(directory, stem + itemExtension),
            new ItemCollectionCodec().Write(records.Items));
        File.WriteAllBytes(
            Path.Combine(directory, stem + effectExtension),
            new EffectCollectionCodec().Write(records.Effects));
    }

    private static Character CreateCharacter() =>
        new(
            new CharacterIdentity(new(1), "Save test", Race.Human, CharacterClass.Fighter, 0, 0),
            new(),
            new());
}
