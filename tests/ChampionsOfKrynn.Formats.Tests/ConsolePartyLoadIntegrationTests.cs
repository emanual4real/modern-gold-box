using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Game;
using ChampionsOfKrynn.Formats.Characters;
using ModernGoldBox.App;
using ChampionsOfKrynn.Formats.Items;
using ChampionsOfKrynn.Console.MainMenu;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Formats.Tests;

public sealed class ConsolePartyLoadIntegrationTests
{
    [Fact]
    public void ReadiedItemSurvivesPartySaveAndReload()
    {
        // viewchar.pas:519-525, 615-665; saveload.pas:398-407.
        var directory = CreateDirectory();
        try
        {
            var table = new byte[BaseItemRecordCodec.ObservedFileLength];
            var definition = new BaseItemRecordDto(0, 1, 0, 0, 0, 0, 0, 0, 0, 1, 8, 0, 1, 0x08, 0, 0);
            new BaseItemRecordCodec().Write(definition).CopyTo(table, BaseItemRecordCodec.HeaderLength + 3 * BaseItemRecordCodec.SerializedLength);
            var itemsPath = Path.Combine(directory, "ITEMS");
            File.WriteAllBytes(itemsPath, table);
            var character = CreateCharacter(1, "Tika");
            character.Abilities[Ability.Strength] = new(10, 10);
            character.Abilities[Ability.Dexterity] = new(10, 10);
            character.Progression.SetClassLevel(2, 1);
            character.Runtime.ClassMask = 0x08;
            character.AddItem(new(new(1), "Sword", new(3),
                new ChampionsOfKrynn.Core.Items.StandardItemData(0, new(0), 0)) { Quantity = 1 });
            var saves = new PartySaveService(directory);
            var reader = new PartySaveReader();
            using var input = new StringReader("4\n1\ni\nr\n1\n\n\n7\nA\n9\ny\n");
            using var output = new StringWriter();

            new ConsoleMainMenu(saves.Save, () => reader.DiscoverModern(directory),
                slot => reader.ReadModern(directory, slot), () => ItemsCatalogLoader.Load(itemsPath))
                .Run(new(GameLoopPhase.MainMenu), new Party([character]),
                    new SystemRandom(new Random(1)), input, output,
                    (_, _, _) => throw new InvalidOperationException(), (_, _) => throw new InvalidOperationException(),
                    () => [], (_, _) => throw new InvalidOperationException());

            var restored = Assert.Single(reader.ReadModern(directory, 'A').Party.Members);
            Assert.True(Assert.Single(restored.Inventory).Equipped);
            Assert.Contains("Sword readied.", output.ToString());
            // saveload.pas:824: a completed save clears the bottom line
            // and reports nothing.
            Assert.DoesNotContain("Save failed", output.ToString());
            Assert.DoesNotContain("Saved party", output.ToString());
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void ModifiedCharacterIsRetainedWhenPartyIsSavedAndLoaded()
    {
        var directory = CreateDirectory();
        try
        {
            var character = CreateCharacter(1, "Tika");
            character.Progression.Experience = 2001;
            character.Progression.SetClassLevel(2, 1);
            foreach (var ability in Enum.GetValues<Ability>())
                character.Abilities[ability] = new(10, 10);
            var saves = new PartySaveService(directory);
            var reader = new PartySaveReader();
            using var input = new StringReader("3\n1\n1\na\n8\nNew Name\nk\n7\nA\n9\ny\n");
            using var output = new StringWriter();

            new ConsoleMainMenu(saves.Save, () => reader.DiscoverModern(directory),
                slot => reader.ReadModern(directory, slot))
                .Run(new(GameLoopPhase.MainMenu), new Party([character]),
                    new SystemRandom(new Random(1)), input, output,
                    (_, _, _) => throw new InvalidOperationException(), (_, _) => throw new InvalidOperationException(),
                    () => [], (_, _) => throw new InvalidOperationException());

            var restored = Assert.Single(reader.ReadModern(directory, 'A').Party.Members);
            Assert.Equal("New Name", restored.Identity.Name);
            Assert.Equal(11, restored.Abilities[Ability.Strength].Current);
            Assert.Equal(11, restored.Abilities[Ability.Strength].Base);
            // saveload.pas:824: a completed save clears the bottom line
            // and reports nothing.
            Assert.DoesNotContain("Save failed", output.ToString());
            Assert.DoesNotContain("Saved party", output.ToString());
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void LoadsPartyAndRetainsModernSessionStateWhenSavingAgain()
    {
        // saveload.pas:641-650,674-693: select a slot and restore its ordered party.
        var directory = CreateDirectory();
        try
        {
            var first = CreateCharacter(1, "Tika");
            var second = CreateCharacter(2, "Tanis");
            var session = new CampSession(new Party([first, second]));
            session.Party.Select(second.Identity.Id);
            session.AdvanceTime(45);
            second.Spells.SetPreparationElapsedMinutes(35);
            var saves = new PartySaveService(directory);
            var reader = new PartySaveReader();
            saves.Save(session, 'B', false);
            using var input = new StringReader("3\nb\n7\nc\n9\ny\n");
            using var output = new StringWriter();

            var loaded = new ConsoleMainMenu(saves.Save, () => reader.DiscoverModern(directory),
                slot => reader.ReadModern(directory, slot))
                .Run(new(GameLoopPhase.MainMenu), new Party(), new SystemRandom(new Random(1)), input, output,
                    (_, _, _) => throw new InvalidOperationException(), (_, _) => throw new InvalidOperationException(),
                    () => [], (_, _) => throw new InvalidOperationException());

            var restored = reader.Read(directory, 'C');
            Assert.Equal(["Tika", "Tanis"], restored.Party.Members.Select(member => member.Identity.Name));
            Assert.Equal("Tanis", restored.Party.Current!.Identity.Name);
            Assert.Equal(45, restored.NaturalHealingElapsedMinutes);
            Assert.Equal(35, restored.Party.Current.Spells.SpellPreparationElapsedMinutes);
            Assert.Equal(session.Clock.Snapshot(), restored.Clock.Snapshot());
            Assert.Equal("Tanis", loaded.Party.Current!.Identity.Name);
            Assert.Contains("Loaded party save B.", output.ToString());
            Assert.Contains("Party: Tika, Tanis", output.ToString());
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CorruptManifestOrMemberDoesNotPartiallyLoadParty(bool corruptManifest)
    {
        var directory = CreateDirectory();
        try
        {
            var saves = new PartySaveService(directory);
            saves.Save(new Party([CreateCharacter(1, "Tika")]), 'A', false);
            File.WriteAllBytes(Path.Combine(directory, corruptManifest ? "SAVGAMA.COK" : "CHRDATA1.who"), [1, 2]);
            var reader = new PartySaveReader();
            var party = new Party();
            using var input = new StringReader("3\nA\n5\n");
            using var output = new StringWriter();

            var result = new ConsoleMainMenu(saves.Save, () => reader.DiscoverModern(directory),
                slot => reader.ReadModern(directory, slot))
                .Run(new(GameLoopPhase.MainMenu), party, new SystemRandom(new Random(1)), input, output,
                    (_, _, _) => throw new InvalidOperationException(), (_, _) => throw new InvalidOperationException(),
                    () => [], (_, _) => throw new InvalidOperationException());

            Assert.Same(party, result.Party);
            Assert.Empty(party.Members);
            Assert.Contains("Load failed:", output.ToString());
            Assert.DoesNotContain("Loaded party save", output.ToString());
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Theory]
    [InlineData("SAVGAMA.COK")]
    [InlineData("CHRDATA1.who")]
    public void CanonicalCaseVariantLoadsDespiteDuplicateArtifact(string name)
    {
        if (OperatingSystem.IsWindows()) return;
        var directory = CreateDirectory();
        try
        {
            var saves = new PartySaveService(directory);
            saves.Save(new Party([CreateCharacter(1, "Tika")]), 'A', false);
            File.Copy(Path.Combine(directory, name), Path.Combine(directory, name.ToLowerInvariant()));
            var reader = new PartySaveReader();
            var party = new Party();
            using var input = new StringReader("3\nA\n5\n");
            using var output = new StringWriter();

            var result = new ConsoleMainMenu(saves.Save, () => reader.DiscoverModern(directory),
                slot => reader.ReadModern(directory, slot))
                .Run(new(GameLoopPhase.MainMenu), party, new SystemRandom(new Random(1)), input, output,
                    (_, _, _) => throw new InvalidOperationException(), (_, _) => throw new InvalidOperationException(),
                    () => [], (_, _) => throw new InvalidOperationException());

            Assert.NotSame(party, result.Party);
            Assert.Single(result.Party.Members);
            Assert.Empty(party.Members);
            Assert.Contains("Loaded party save A.", output.ToString());
            Assert.DoesNotContain(
                "Multiple files match",
                output.ToString());
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void StandaloneCharacterIsNotListedAsSavedGame()
    {
        var directory = CreateDirectory();
        try
        {
            new CharacterSaveWriter().Write(CreateCharacter(1, "A"), Path.Combine(directory, "A"));
            var reader = new PartySaveReader();
            using var input = new StringReader("3\n5\n");
            using var output = new StringWriter();

            var result = new ConsoleMainMenu((_, _, _) => throw new InvalidOperationException(),
                () => reader.DiscoverModern(directory), slot => reader.ReadModern(directory, slot))
                .Run(new(GameLoopPhase.MainMenu), new Party(), new SystemRandom(new Random(1)), input, output,
                    (_, _, _) => throw new InvalidOperationException(), (_, _) => throw new InvalidOperationException(),
                    () => [], (_, _) => throw new InvalidOperationException());

            Assert.Empty(result.Party.Members);
            Assert.Contains("No saved games found.", output.ToString());
            Assert.Throws<FileNotFoundException>(() => reader.ReadModern(directory, 'A'));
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
        var directory = Path.Combine(Path.GetTempPath(), $"cok-load-menu-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        return directory;
    }
}
