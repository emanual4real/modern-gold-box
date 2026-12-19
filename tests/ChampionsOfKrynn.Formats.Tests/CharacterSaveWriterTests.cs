using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Core.Camp;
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
    public void RoundTripsSavingThrowState()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"cok-save-{Guid.NewGuid():N}");
        try
        {
            var character = CreateCharacter();
            character.SavingThrows.Bonus = -2;
            character.SavingThrows.Set(0, 13);
            character.SavingThrows.Set(4, 9);

            new CharacterSaveWriter().Write(character, Path.Combine(directory, "saves"));
            var loaded = new CharacterSaveReader().Read(
                directory,
                "saves",
                new(1),
                _ => new(1));

            Assert.Equal(-2, loaded.SavingThrows.Bonus);
            Assert.Equal(13, loaded.SavingThrows.Get(0));
            Assert.Equal(9, loaded.SavingThrows.Get(4));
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

    [Fact]
    public void WritesModernSessionSidecarWithoutChangingLegacyRecordSize()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"cok-save-{Guid.NewGuid():N}");
        try
        {
            var session = new CampSession(new Party([CreateCharacter()]));
            session.Clock.Advance(ModernGoldBox.Engine.GameClockUnit.Minute, 75);
            session.AdvanceTime(100);

            var files = new CharacterSaveWriter().Write(
                session,
                Path.Combine(directory, "modern"));

            Assert.True(File.Exists(files.Modern));
            Assert.Equal(CharacterRecordCodec.SerializedLength, new FileInfo(files.Character).Length);
            var state = new CharacterSaveReader().ReadModernState(directory, "modern");
            Assert.NotNull(state);
            Assert.Equal(1, state.Version);
            Assert.Equal(5, state.Clock[1]);
            Assert.Equal(5, state.Clock[2]);
            Assert.Equal(2, state.Clock[3]);
            Assert.Equal(100, state.NaturalHealingElapsedMinutes);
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
    public void ReadsVersionOneSidecarThatStillHoldsSpellPreparationProgress()
    {
        // Sidecars written before 2026-12-19 carry the removed modern
        // SpellPreparationElapsedMinutes map; it is ignored on load.
        var json = """
            {
              "Version": 1,
              "Clock": [0, 5, 5, 2, 0, 0, 0],
              "NaturalHealingElapsedMinutes": 100,
              "SaveCountSinceChallenge": 1,
              "SpellPreparationElapsedMinutes": { "1": 25 }
            }
            """u8;

        var state = new ModernCharacterSaveCodec().Read(json);

        Assert.Equal(1, state.Version);
        Assert.Equal(100, state.NaturalHealingElapsedMinutes);
        Assert.Equal(1, state.SaveCountSinceChallenge);
    }

    [Fact]
    public void WrittenSidecarOmitsSpellPreparationProgress()
    {
        var data = new ModernCharacterSaveCodec().Write(
            new(ModernCharacterSaveCodec.CurrentVersion, [0, 0, 0, 0, 0, 0, 0], 0, 0));

        Assert.DoesNotContain(
            "SpellPreparationElapsedMinutes",
            System.Text.Encoding.UTF8.GetString(data));
    }

    [Fact]
    public void RestoresModernSessionSidecarState()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"cok-save-{Guid.NewGuid():N}");
        try
        {
            var original = new CampSession(new Party([CreateCharacter()]));
            original.Clock.Advance(ModernGoldBox.Engine.GameClockUnit.Hour, 3);
            original.AdvanceTime(100);
            original.RegisterSave();
            new CharacterSaveWriter().Write(original, Path.Combine(directory, "modern"));
            var reader = new CharacterSaveReader();
            var state = reader.ReadModernState(directory, "modern");
            Assert.NotNull(state);
            var restored = new CampSession(
                new Party([reader.Read(directory, "modern", new(1), _ => new(1))]));

            restored.RestoreModernState(
                state.Clock,
                state.NaturalHealingElapsedMinutes,
                state.SaveCountSinceChallenge);

            Assert.Equal(100, restored.NaturalHealingElapsedMinutes);
            Assert.Equal(1, restored.SaveCountSinceChallenge);
            Assert.Equal(4, restored.Clock[ModernGoldBox.Engine.GameClockUnit.Hour]);
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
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
