using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Formats.Characters;
using ChampionsOfKrynn.Formats.Items;
using ChampionsOfKrynn.Formats.Magic;

namespace ChampionsOfKrynn.Formats.Tests;

public sealed class CharacterSaveWriterTests
{
    [Fact]
    public void WritesRoundTrippableCharacterItemAndEffectFiles()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"cok-save-{Guid.NewGuid():N}");
        try
        {
            var character = CreateCharacter();
            var stem = Path.Combine(directory, "testsave");

            var files = new CharacterSaveWriter().Write(character, stem);

            Assert.Equal(CharacterRecordCodec.SerializedLength, new FileInfo(files.Character).Length);
            Assert.Equal(ItemRecordCodec.SerializedLength, new FileInfo(files.Items).Length);
            Assert.Equal(EffectRecordCodec.SerializedLength, new FileInfo(files.Effects).Length);
            var loaded = new CharacterSaveMapper().ToDomain(
                new CharacterRecordCodec().Read(File.ReadAllBytes(files.Character)),
                new ItemCollectionCodec().Read(File.ReadAllBytes(files.Items)),
                new EffectCollectionCodec().Read(File.ReadAllBytes(files.Effects)),
                new(1),
                _ => new(7));
            Assert.Equal("Save test", loaded.Identity.Name);
            Assert.Single(loaded.Inventory);
            Assert.Equal("Synthetic sword", loaded.Inventory[0].Name);
            Assert.Single(loaded.Effects);
            Assert.Equal(KnownEffectIds.PoisonDamage, loaded.Effects[0].Id);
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
    public void RefusesOverwriteByDefault()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"cok-save-{Guid.NewGuid():N}");
        try
        {
            var writer = new CharacterSaveWriter();
            var stem = Path.Combine(directory, "testsave");
            writer.Write(CreateCharacter(), stem);

            var error = Assert.Throws<IOException>(() => writer.Write(CreateCharacter(), stem));

            Assert.Contains("overwriting", error.Message);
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
    public void RejectsProtectedOutputDirectory()
    {
        var protectedRoot = Path.Combine(Path.GetTempPath(), $"cok-protected-{Guid.NewGuid():N}");
        try
        {
            var writer = new CharacterSaveWriter([protectedRoot]);

            var error = Assert.Throws<IOException>(() =>
                writer.Write(CreateCharacter(), Path.Combine(protectedRoot, "child", "save")));

            Assert.Contains("protected", error.Message);
            Assert.False(Directory.Exists(protectedRoot));
        }
        finally
        {
            if (Directory.Exists(protectedRoot))
            {
                Directory.Delete(protectedRoot, recursive: true);
            }
        }
    }

    private static Character CreateCharacter()
    {
        var character = new Character(
            new CharacterIdentity(new(1), "Save test", Race.Human, CharacterClass.Fighter, 0, 0),
            new(),
            new())
        {
            CurrentHitPoints = 12,
            MaximumHitPoints = 20,
        };
        character.AddItem(new(
            new(7),
            "Synthetic sword",
            KnownItemTypes.Hoopak,
            new StandardItemData(0, new(0), 0))
        {
            Quantity = 1,
        });
        character.AddEffect(new(KnownEffectIds.PoisonDamage, 12, 4, 1));
        return character;
    }
}
