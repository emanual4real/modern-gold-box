using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Formats.Characters;

namespace ChampionsOfKrynn.Formats.Tests;

public sealed class PartySaveWriterTests
{
    [Fact]
    public void WritesAndRestoresPartyInOrderWithSelectedMember()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"cok-party-{Guid.NewGuid():N}");
        try
        {
            var first = CreateCharacter(7, "First");
            var second = CreateCharacter(12, "Second");
            second.Spells.SetPreparationElapsedMinutes(35);
            var session = new CampSession(new Party([first, second]));
            session.Party.Select(new(12));
            session.AdvanceTime(45);
            session.Clock.Advance(ModernGoldBox.Engine.GameClockUnit.Hour, 2);

            var files = new PartySaveWriter().Write(session, directory, 'A');
            var restored = new PartySaveReader().Read(directory, 'A');

            Assert.Equal("SAVGAMA.COK", Path.GetFileName(files.Manifest));
            Assert.Equal(
                ["CHRDATA1", "CHRDATA2"],
                files.Characters.Select(file => Path.GetFileNameWithoutExtension(file.Character)));
            Assert.Equal([7, 12], restored.Party.Members.Select(member => member.Identity.Id.Value));
            Assert.Equal(12, restored.Party.Current!.Identity.Id.Value);
            Assert.Equal(45, restored.NaturalHealingElapsedMinutes);
            Assert.Equal(2, restored.Clock[ModernGoldBox.Engine.GameClockUnit.Hour]);
            Assert.Equal(35, restored.Party.Current.Spells.SpellPreparationElapsedMinutes);
            Assert.Equal(12, session.Party.Current!.Identity.Id.Value);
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
    public void RestHealingContinuesFromSavedCarry()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"cok-party-{Guid.NewGuid():N}");
        try
        {
            var character = CreateCharacter(1, "One");
            character.MaximumHitPoints = 10;
            character.CurrentHitPoints = 5;
            var session = new CampSession(new Party([character]));
            session.AdvanceRestTime(1_435);
            new PartySaveWriter().Write(session, directory, 'A');

            var restored = new PartySaveReader().Read(directory, 'A');
            var advance = restored.AdvanceRestTime(5);

            Assert.Equal(6, Assert.Single(restored.Party.Members).CurrentHitPoints);
            Assert.Equal(1, Assert.Single(advance.NaturalHealing).HitPointsRestored);
            Assert.Equal(0, restored.NaturalHealingElapsedMinutes);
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
        var directory = Path.Combine(Path.GetTempPath(), $"cok-party-{Guid.NewGuid():N}");
        try
        {
            var session = new CampSession(new Party([CreateCharacter(1, "One")]));
            var writer = new PartySaveWriter();
            writer.Write(session, directory, 'B');

            var error = Assert.Throws<IOException>(
                () => writer.Write(session, directory, 'B'));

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
    public void RejectsInvalidSlot()
    {
        var session = new CampSession(new Party([CreateCharacter(1, "One")]));

        Assert.Throws<ArgumentOutOfRangeException>(
            () => new PartySaveWriter().Write(session, Path.GetTempPath(), 'K'));
    }

    [Fact]
    public void ReaderRejectsManifestSlotMismatch()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"cok-party-{Guid.NewGuid():N}");
        try
        {
            var session = new CampSession(new Party([CreateCharacter(1, "One")]));
            new PartySaveWriter().Write(session, directory, 'A');
            File.Move(
                Path.Combine(directory, "SAVGAMA.COK"),
                Path.Combine(directory, "SAVGAMB.COK"));

            var error = Assert.Throws<InvalidDataException>(
                () => new PartySaveReader().Read(directory, 'B'));

            Assert.Contains("does not match", error.Message);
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
    public void DiscoversAndLoadsLegacyCharacterSaveSlotsAlongsidePartySlots()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"cok-party-{Guid.NewGuid():N}");
        try
        {
            var characterWriter = new CharacterSaveWriter();
            characterWriter.Write(CreateCharacter(1, "Legacy"), Path.Combine(directory, "a"));
            var party = new CampSession(new Party([CreateCharacter(2, "Party")]));
            new PartySaveWriter().Write(party, directory, 'B');

            var reader = new PartySaveReader();

            Assert.Equal(['A', 'B'], reader.Discover(directory));
            var loaded = reader.Read(directory, 'A');
            Assert.Equal("Legacy", Assert.Single(loaded.Party.Members).Identity.Name);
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
    public void RejectsMalformedPartyManifest()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"cok-party-{Guid.NewGuid():N}");
        try
        {
            Directory.CreateDirectory(directory);
            File.WriteAllText(
                Path.Combine(directory, "SAVGAMA.COK"),
                """{"Version":1,"Slot":"A","SelectedCharacterId":1,"Members":[]}""");

            var error = Assert.Throws<InvalidDataException>(
                () => new PartySaveReader().Read(directory, 'A'));

            Assert.Contains("one to eight", error.Message);
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }

    private static Character CreateCharacter(int id, string name) =>
        new(
            new CharacterIdentity(new(id), name, Race.Human, CharacterClass.Fighter, 0, 0),
            new(),
            new())
        {
            CurrentHitPoints = 10,
            MaximumHitPoints = 10,
        };
}
