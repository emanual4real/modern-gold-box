using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Game;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Formats.Characters;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Formats.Tests;

public sealed class PartySaveServiceTests
{
    [Fact]
    public void OverwriteReplacesTheSlotFileAndRefusesWithoutPermission()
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
            Assert.Equal(["slotA.cok-save.json"],
                Directory.GetFiles(directory).Select(Path.GetFileName).ToArray());
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void LoadingRecalculatesEachMemberOnlyWhenAsked()
    {
        // saveload.pas:LoadGame, lines 677-684, loads each member through
        // LoadChar, which ends with RecalcStats then RecalcClassStats
        // (lines 511-512). charhlp.pas:723-726: with no primary weapon
        // thac0Adj is thac0Base plus the Strength to-hit adjustment, and
        // RecalcStats runs before RecalcClassStats can change thac0Base.
        var directory = CreateDirectory();
        try
        {
            var saved = CreateCharacter(1, "Tika");
            saved.Runtime.AdjustedThac0 = 99;
            new PartySaveService(directory).Save(new Party([saved]), 'A', false);

            var unchanged = Assert.Single(
                new PartySaveReader().Read(directory, 'A').Party.Members);
            Assert.Equal((byte?)99, unchanged.Runtime.AdjustedThac0);
            var storedBaseThac0 = unchanged.Progression.BaseThac0;

            var loaded = Assert.Single(
                new PartySaveReader(
                        new LoadedCharacterRecalculation(
                            new BaseItemCatalog([])))
                    .Read(directory, 'A').Party.Members);

            Assert.Equal(
                storedBaseThac0 +
                    CharacterCombatAdjustments.StrengthToHit(loaded),
                (int)loaded.Runtime.AdjustedThac0!);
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
            new CreatedCharacterSaveService(directory).Save(character, "TIKA");
            var rosterFile = Path.Combine(directory, "TIKA.cok-character.json");
            Assert.True(File.Exists(rosterFile));

            new PartySaveService(directory).Save(new Party([character]), 'A', false);

            Assert.False(File.Exists(rosterFile));
            Assert.True(File.Exists(Path.Combine(directory, "slotA.cok-save.json")));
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
            character.Abilities[Ability.Strength] = new(18, 18);

            saves.Save(party, 'A', true);
            var restored = new PartySaveReader().Read(directory, 'A');

            var member = Assert.Single(restored.Party.Members);
            Assert.Equal("Tanis", member.Identity.Name);
            Assert.Equal(18, member.Abilities[Ability.Strength].Current);
            Assert.Single(Directory.GetFiles(directory, "slotA.cok-save.json"));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void RefusesUnreadableOrAmbiguousTargetsWithoutChangingThem()
    {
        var directory = CreateDirectory();
        try
        {
            var saves = new PartySaveService(directory);
            var party = new Party([CreateCharacter(1, "Tika")]);
            saves.Save(party, 'A', false);
            var slot = Path.Combine(directory, "slotA.cok-save.json");
            var duplicate = Path.Combine(directory, "SLOTA.COK-SAVE.JSON");
            if (!OperatingSystem.IsWindows())
            {
                File.Copy(slot, duplicate);
                Assert.Throws<IOException>(() => saves.Save(party, 'A', true));
                File.Delete(duplicate);
            }

            Assert.True(File.Exists(slot));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void RejectsSlotsOutsideAToJ()
    {
        var directory = CreateDirectory();
        try
        {
            var party = new Party([CreateCharacter(1, "Tika")]);
            Assert.Throws<ArgumentOutOfRangeException>(
                () => new PartySaveService(directory).Save(party, 'K', false));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void FailedSaveLeavesExistingPartySaveIntact()
    {
        var directory = CreateDirectory();
        try
        {
            var saves = new PartySaveService(directory);
            saves.Save(new Party([CreateCharacter(1, "Tika")]), 'A', false);

            Assert.ThrowsAny<Exception>(() => saves.Save(new Party(), 'A', true));

            Assert.Equal("Tika", Assert.Single(new PartySaveReader().Read(directory, 'A').Party.Members).Identity.Name);
            Assert.Empty(Directory.GetDirectories(directory));
            Assert.Single(Directory.GetFiles(directory));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void InvalidSlotFileIsReportedWithoutOverwritingIt()
    {
        var directory = CreateDirectory();
        try
        {
            var slot = Path.Combine(directory, "slotA.cok-save.json");
            File.WriteAllText(slot, "{");

            Assert.Throws<InvalidDataException>(() =>
                new PartySaveReader().Read(directory, 'A'));
            Assert.Equal("{", File.ReadAllText(slot));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void DiscoversOnlySlotFiles()
    {
        var directory = CreateDirectory();
        try
        {
            var saves = new PartySaveService(directory);
            saves.Save(new Party([CreateCharacter(1, "Tika")]), 'C', false);
            File.WriteAllText(Path.Combine(directory, "notes.json"), "{}");

            Assert.Equal(['C'], new PartySaveReader().Discover(directory));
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
