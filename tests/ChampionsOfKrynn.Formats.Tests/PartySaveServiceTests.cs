using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Game;
using ChampionsOfKrynn.Formats.Characters;
using ChampionsOfKrynn.Console.MainMenu;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Formats.Tests;

public sealed class PartySaveServiceTests
{
    [Fact]
    public void MenuSavesAndReplacesOccupiedSlotWithoutConfirmation()
    {
        // saveload.pas:761-764,805-822: choose A-J and save ordered party members.
        // saveload.pas:767-778,824: an occupied slot is rewritten with no
        // overwrite prompt, and the bottom line is cleared with no message.
        var directory = CreateDirectory();
        try
        {
            var first = CreateCharacter(1, "Tika");
            var second = CreateCharacter(2, "Tanis");
            var party = new Party([first, second]);
            party.Select(second.Identity.Id);
            var saves = new PartySaveService(directory);
            using var input = new StringReader("7\na\n7\na\n9\ny\n");
            using var output = new StringWriter();
            var attempts = new List<bool>();
            new ConsoleMainMenu((selected, slot, overwrite) =>
            {
                attempts.Add(overwrite);
                if (attempts.Count == 2) first.CurrentHitPoints = 3;
                return saves.Save(selected, slot, overwrite);
            }, () => [], _ => throw new InvalidOperationException()).Run(
                new(GameLoopPhase.MainMenu), party, new SystemRandom(new Random(1)), input, output,
                (_, _, _) => throw new InvalidOperationException(), (_, _) => throw new InvalidOperationException(),
                () => [], (_, _) => throw new InvalidOperationException());

            var restored = new PartySaveReader().Read(directory, 'A');
            Assert.Equal(["Tika", "Tanis"], restored.Party.Members.Select(member => member.Identity.Name));
            Assert.Equal((byte)3, restored.Party.Members[0].CurrentHitPoints);
            Assert.Equal("Tanis", restored.Party.Current!.Identity.Name);
            Assert.Same(second, party.Current);
            Assert.Equal([false, false, true], attempts);
            Assert.DoesNotContain("Overwrite", output.ToString());
            Assert.DoesNotContain("Save canceled.", output.ToString());
            Assert.DoesNotContain("Saved party to", output.ToString());
            Assert.DoesNotContain("Save failed", output.ToString());
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void OverwriteSmallerPartyRemovesOldMemberFiles()
    {
        var directory = CreateDirectory();
        try
        {
            var saves = new PartySaveService(directory);
            var first = CreateCharacter(1, "Tika");
            var second = CreateCharacter(2, "Tanis");
            saves.Save(new Party([first, second]), 'A', false);
            Assert.Throws<PartySaveConflictException>(() => saves.Save(new Party([first]), 'A', false));

            saves.Save(new Party([first]), 'A', true);

            Assert.Single(new PartySaveReader().Read(directory, 'A').Party.Members);
            Assert.Empty(Directory.GetFiles(directory, "CHRDATA2.*"));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void PartySaveRemovesMatchingStandaloneCharacterFiles()
    {
        var directory = CreateDirectory();
        try
        {
            var character = CreateCharacter(1, "Tika");
            new CharacterSaveWriter().Write(
                character,
                Path.Combine(directory, "TIKA"));
            var saves = new PartySaveService(directory);

            saves.Save(
                new Party([character]),
                'A',
                false);

            Assert.False(File.Exists(
                Path.Combine(directory, "TIKA.who")));
            Assert.False(File.Exists(
                Path.Combine(directory, "TIKA.stf")));
            Assert.False(File.Exists(
                Path.Combine(directory, "TIKA.sfx")));
            Assert.True(File.Exists(
                Path.Combine(directory, "SAVGAMA.COK")));
            Assert.True(File.Exists(
                Path.Combine(directory, "CHRDATA1.who")));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void ModifiedPartyCanOverwriteAndReloadSlotWithoutDuplicates()
    {
        var directory = CreateDirectory();
        try
        {
            var character = CreateCharacter(1, "Tika");
            var saves = new PartySaveService(directory);
            var party = new Party([character]);
            saves.Save(party, 'A', false);
            character.Identity.Rename("Tanis");
            character.Abilities[Ability.Strength] =
                new(18, 18);

            saves.Save(party, 'A', true);
            var restored = new PartySaveReader()
                .Read(directory, 'A');

            Assert.Equal(
                "Tanis",
                Assert.Single(restored.Party.Members)
                    .Identity.Name);
            Assert.Single(
                Directory.GetFiles(
                    directory,
                    "SAVGAMA.COK"));
            Assert.Single(
                Directory.GetFiles(
                    directory,
                    "CHRDATA1.who"));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void RefusesLegacyAndUnownedFilesWithoutChangingThem()
    {
        var directory = CreateDirectory();
        try
        {
            var saves = new PartySaveService(directory);
            var party = new Party([CreateCharacter(1, "Tika")]);
            var legacy = Path.Combine(directory, "savgama.dat");
            File.WriteAllBytes(legacy, [1]);
            Assert.Throws<IOException>(() => saves.Save(party, 'A', true));
            Assert.Equal(new byte[] { 1 }, File.ReadAllBytes(legacy));
            File.Delete(legacy);
            var orphan = Path.Combine(directory, "CHRDATA1.stf");
            File.WriteAllBytes(orphan, [2]);
            Assert.Throws<IOException>(() => saves.Save(party, 'A', true));
            Assert.Equal(new byte[] { 2 }, File.ReadAllBytes(orphan));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void RejectsAmbiguousAndLinkedTargets()
    {
        if (OperatingSystem.IsWindows()) return;
        var directory = CreateDirectory();
        try
        {
            var saves = new PartySaveService(directory);
            var party = new Party([CreateCharacter(1, "Tika")]);
            saves.Save(party, 'A', false);
            var manifest = Path.Combine(directory, "SAVGAMA.COK");
            var duplicate = Path.Combine(directory, "savgama.cok");
            File.Copy(manifest, duplicate);
            Assert.Throws<IOException>(() => saves.Save(party, 'A', true));
            File.Delete(duplicate);
            var link = Path.Combine(directory, "CHRDATA1.sfx");
            File.Delete(link);
            File.CreateSymbolicLink(link, Path.Combine(directory, "CHRDATA1.stf"));
            Assert.Throws<IOException>(() => saves.Save(party, 'A', true));
            Assert.True(File.Exists(manifest));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void StagingFailureLeavesExistingPartySaveIntact()
    {
        var directory = CreateDirectory();
        try
        {
            var saves = new PartySaveService(directory);
            saves.Save(new Party([CreateCharacter(1, "Tika")]), 'A', false);

            Assert.Throws<InvalidOperationException>(() => saves.Save(new Party(), 'A', true));

            Assert.Equal("Tika", Assert.Single(new PartySaveReader().Read(directory, 'A').Party.Members).Identity.Name);
            Assert.Empty(Directory.GetDirectories(directory));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void InvalidManifestIsReportedWithoutOverwritingIt()
    {
        var directory = CreateDirectory();
        try
        {
            var manifest = Path.Combine(directory, "SAVGAMA.COK");
            File.WriteAllText(manifest, "{");

            var error = Assert.Throws<InvalidDataException>(() =>
                new PartySaveService(directory).Save(new Party([CreateCharacter(1, "Tika")]), 'A', true));

            Assert.Contains("not valid JSON", error.Message);
            Assert.Equal("{", File.ReadAllText(manifest));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void RejectsProtectedAndLinkedSaveDirectories()
    {
        var directory = CreateDirectory();
        try
        {
            var party = new Party([CreateCharacter(1, "Tika")]);
            Assert.Throws<IOException>(() => new PartySaveService(
                Path.Combine(directory, "original content", "saves")).Save(party, 'A', false));
            Assert.Throws<IOException>(() => new PartySaveService(
                Path.Combine(directory, "archive", "saves")).Save(party, 'A', false));
            if (!OperatingSystem.IsWindows())
            {
                var target = Path.Combine(directory, "target");
                Directory.CreateDirectory(target);
                var link = Path.Combine(directory, "link");
                Directory.CreateSymbolicLink(link, target);
                Assert.Throws<IOException>(() => new PartySaveService(link).Save(party, 'A', false));
                Assert.Empty(Directory.GetFiles(target));
            }
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static Character CreateCharacter(int id, string name) =>
        new(new CharacterIdentity(new(id), name, Race.Human, CharacterClass.Fighter, 0, 0),
            new(), new()) { CurrentHitPoints = 8, MaximumHitPoints = 8 };

    private static string CreateDirectory()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"cok-party-menu-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        return directory;
    }
}
