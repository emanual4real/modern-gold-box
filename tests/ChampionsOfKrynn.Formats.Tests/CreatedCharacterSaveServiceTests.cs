using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Formats.Characters;

namespace ChampionsOfKrynn.Formats.Tests;

public sealed class CreatedCharacterSaveServiceTests
{
    [Fact]
    public void SavesAndReloadsCreatedCharacterWithoutOverwritingCaseInsensitiveCollision()
    {
        var directory = CreateTemporaryDirectory();
        try
        {
            var character = CreateCharacter();
            var service = new CreatedCharacterSaveService(directory);
            var path = service.Save(character, "TIKA");
            var saved = File.ReadAllBytes(path);
            var loaded = new CharacterSaveReader().Read(directory, "TIKA", new(2), index => new(index + 1));

            Assert.Equal("Tika", loaded.Identity.Name);
            Assert.Equal(character.MaximumHitPoints, loaded.MaximumHitPoints);
            Assert.Equal(["TIKA"], new CharacterSaveReader().Discover(directory));
            Assert.Equal(Path.Combine(directory, "TIKA.cok-character.json"), path);
            Assert.Single(Directory.GetFiles(directory));
            Assert.Throws<CharacterSaveConflictException>(() => service.Save(character, "tika"));
            Assert.Equal(saved, File.ReadAllBytes(path));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void RejectsUnsafeNamesAndProtectedDirectories()
    {
        var directory = CreateTemporaryDirectory();
        try
        {
            var character = CreateCharacter();
            Assert.Throws<ArgumentException>(() => new CreatedCharacterSaveService(directory).Save(character, "../bad"));
            Assert.Throws<IOException>(() => new CreatedCharacterSaveService(
                Path.Combine(directory, "original content", "saves")).Save(character, "TIKA"));
            Assert.Throws<IOException>(() => new CreatedCharacterSaveService(
                Path.Combine(directory, "archive", "saves")).Save(character, "TIKA"));
            Assert.False(Directory.Exists(Path.Combine(directory, "original content")));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void RejectsSymbolicLinkSaveDirectory()
    {
        if (OperatingSystem.IsWindows()) return;
        var directory = CreateTemporaryDirectory();
        try
        {
            var target = Path.Combine(directory, "target");
            Directory.CreateDirectory(target);
            var link = Path.Combine(directory, "saves");
            Directory.CreateSymbolicLink(link, target);
            Assert.Throws<IOException>(() => new CreatedCharacterSaveService(link).Save(CreateCharacter(), "TIKA"));
            Assert.Empty(Directory.GetFiles(target));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void ConfirmedOverwriteUpdatesExistingCaseInsensitiveSave()
    {
        var directory = CreateTemporaryDirectory();
        try
        {
            var service = new CreatedCharacterSaveService(directory);
            var character = CreateCharacter();
            service.Save(character, "TIKA");
            File.Move(Path.Combine(directory, "TIKA.cok-character.json"), Path.Combine(directory, "tika.COK-CHARACTER.JSON"));
            character.CurrentHitPoints = 3;

            var result = service.Save(character, "TIKA", overwrite: true);

            Assert.Equal(Path.Combine(directory, "tika.COK-CHARACTER.JSON"), result);
            Assert.Equal((byte)3, new CharacterSaveReader().Read(directory, "TIKA", new(2), i => new(i + 1)).CurrentHitPoints);
            Assert.Single(Directory.GetFiles(directory));
            Assert.Empty(Directory.GetDirectories(directory));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void ADirectoryInPlaceOfTheFileIsRefusedAndKept()
    {
        var directory = CreateTemporaryDirectory();
        try
        {
            var blocker = Path.Combine(directory, "TIKA.cok-character.json");
            Directory.CreateDirectory(blocker);

            Assert.Throws<IOException>(() => new CreatedCharacterSaveService(directory)
                .Save(CreateCharacter(), "TIKA", overwrite: true));

            Assert.True(Directory.Exists(blocker));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void DropRejectsAnotherCharacterAndIgnoresMissingFiles()
    {
        var directory = CreateTemporaryDirectory();
        try
        {
            var service = new CreatedCharacterSaveService(directory);
            var npc = CreateCharacter();
            npc.Identity.SetNpc(0x80);
            var other = new Character(
                new CharacterIdentity(new(2), "Other", Race.Human, CharacterClass.Fighter, 0, 0),
                new(), new());
            other.Identity.SetNpc(0x80);
            service.Save(other, "TIKA");

            Assert.Throws<IOException>(() => service.Delete(npc, "TIKA"));
            Assert.Single(Directory.GetFiles(directory));

            service.Delete(npc, "NOBODY");
            Assert.Single(Directory.GetFiles(directory));
            service.Delete(other, "TIKA");
            Assert.Empty(Directory.GetFiles(directory));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void DropRejectsAmbiguousNames()
    {
        if (OperatingSystem.IsWindows()) return;
        var directory = CreateTemporaryDirectory();
        try
        {
            var service = new CreatedCharacterSaveService(directory);
            var npc = CreateCharacter();
            npc.Identity.SetNpc(0x80);
            service.Save(npc, "TIKA");
            File.Copy(Path.Combine(directory, "TIKA.cok-character.json"), Path.Combine(directory, "tika.COK-CHARACTER.JSON"));

            Assert.Throws<IOException>(() => service.Delete(npc, "TIKA"));
            Assert.Equal(2, Directory.GetFiles(directory).Length);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void DropRejectsMatchingNamesWhenCreatureIdOrNpcClassificationDiffers()
    {
        var directory = CreateTemporaryDirectory();
        try
        {
            var service = new CreatedCharacterSaveService(directory);
            var npc = CreateCharacter();
            npc.Identity.SetNpc(0x80);
            var differentId = new Character(
                new CharacterIdentity(new(1), "Tika", Race.Human, CharacterClass.Fighter, 0, 0)
                { CreatureId = 7 }, new(), new());
            differentId.Identity.SetNpc(0x80);
            var player = CreateCharacter();
            service.Save(player, "TIKA");

            Assert.Throws<IOException>(() => service.Delete(npc, "TIKA"));
            player.Identity.SetNpc(0x80);
            service.Save(player, "TIKA", overwrite: true);
            Assert.Throws<IOException>(() => service.Delete(differentId, "TIKA"));
            Assert.Throws<IOException>(() => service.Delete(CreateCharacter(), "TIKA"));
            Assert.Single(Directory.GetFiles(directory));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static Character CreateCharacter() => new(
        new CharacterIdentity(new(1), "Tika", Race.Human, CharacterClass.Fighter, 0, 0),
        new(), new()) { CurrentHitPoints = 8, MaximumHitPoints = 8 };

    private static string CreateTemporaryDirectory()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"cok-create-character-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        return directory;
    }
}
