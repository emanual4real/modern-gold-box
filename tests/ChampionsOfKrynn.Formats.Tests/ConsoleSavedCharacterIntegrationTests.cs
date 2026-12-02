using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Game;
using ChampionsOfKrynn.Formats.Characters;
using ChampionsOfKrynn.Presentation.MainMenu;
using ModernGoldBox.App;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Formats.Tests;

public sealed class ConsoleSavedCharacterIntegrationTests
{
    [Fact]
    public void MenuAddsSavedCharactersAndRejectsDuplicate()
    {
        // chargen.pas:1158-1242: select saved characters and reject duplicates.
        var directory = Path.Combine(Path.GetTempPath(), $"cok-menu-add-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            var writer = new CharacterSaveWriter();
            writer.Write(CreateCharacter("Tika"), Path.Combine(directory, "TIKA"));
            writer.Write(CreateCharacter("Tanis"), Path.Combine(directory, "TANIS"));
            var service = new SavedCharacterAdditionService(new CharacterSaveReader(), new CharacterDerivedStatCalculator());
            var party = new Party();
            using var input = new StringReader("2\n1\n1\n\n5\n2\n\n9\ny\n");
            using var output = new StringWriter();

            new ConsoleMainMenu((_, _, _) => throw new InvalidOperationException("Party save was not expected."), () => [], _ => throw new InvalidOperationException("Party load was not expected.")).Run(new(GameLoopPhase.MainMenu), party,
                new SystemRandom(new Random(1)), input, output,
                (_, _, _) => throw new InvalidOperationException(),
                (_, _) => throw new InvalidOperationException(),
                () => service.DiscoverSavedCharacters(directory),
                (target, stem) => service.AddToParty(target, directory, stem));

            Assert.Equal(["Tanis", "Tika"], party.Members.Select(member => member.Identity.Name));
            Assert.Equal("Tika", party.Current!.Identity.Name);
            Assert.Contains("Character could not join the party: Duplicate.", output.ToString());
            Assert.Contains("Party: Tanis, Tika", output.ToString());
            var partyMenu = output.ToString().Split("Party: Tanis, Tika")[1];
            Assert.Contains(string.Join(Environment.NewLine,
                "1. Create New Character", "2. Drop Character", "3. Modify Character",
                "4. View Character", "5. Add Character to Party", "6. Remove Character from Party",
                "7. Save Current Game", "8. Begin Adventuring", "9. Exit to DOS"), partyMenu);
            Assert.DoesNotContain("Load Saved Game", partyMenu);
            Assert.DoesNotContain("Initialize Mouse/Joystick", partyMenu);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void MalformedSavedCharacterIsReportedWithoutChangingParty()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"cok-menu-add-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            File.WriteAllBytes(Path.Combine(directory, "BROKEN.who"), [1, 2]);
            var service = new SavedCharacterAdditionService(new CharacterSaveReader(), new CharacterDerivedStatCalculator());
            var party = new Party();
            using var input = new StringReader("2\n1\n\n5\n");
            using var output = new StringWriter();

            new ConsoleMainMenu((_, _, _) => throw new InvalidOperationException("Party save was not expected."), () => [], _ => throw new InvalidOperationException("Party load was not expected.")).Run(new(GameLoopPhase.MainMenu), party,
                new SystemRandom(new Random(1)), input, output,
                (_, _, _) => throw new InvalidOperationException(),
                (_, _) => throw new InvalidOperationException(),
                () => service.DiscoverSavedCharacters(directory),
                (target, stem) => service.AddToParty(target, directory, stem));

            Assert.Empty(party.Members);
            Assert.Contains("Could not load BROKEN:", output.ToString());
            Assert.Contains("must be exactly 409 bytes", output.ToString());
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void RemoveSavesUpdatedCharacterAfterOverwriteConfirmation()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"cok-menu-remove-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            var saves = new CreatedCharacterSaveService(directory);
            var character = CreateCharacter("Tika");
            character.MaximumHitPoints = 8;
            character.CurrentHitPoints = 8;
            saves.Save(character, "TIKA");
            character.CurrentHitPoints = 3;
            var party = new Party([character]);
            using var input = new StringReader("6\n1\ny\n5\n");
            using var output = new StringWriter();
            var reader = new CharacterSaveReader();

            new ConsoleMainMenu((_, _, _) => throw new InvalidOperationException("Party save was not expected."), () => [], _ => throw new InvalidOperationException("Party load was not expected.")).Run(new(GameLoopPhase.MainMenu), party,
                new SystemRandom(new Random(1)), input, output, saves.Save, saves.Delete,
                () => reader.Discover(directory),
                (_, _) => throw new InvalidOperationException());

            Assert.Empty(party.Members);
            Assert.Equal((byte)3, reader.Read(directory, "TIKA", new(2), i => new(i + 1)).CurrentHitPoints);
            Assert.Contains("Tika was saved and removed from the party.", output.ToString());
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void DeclinedOverwriteSavesRenamedCharacterWithoutReplacingOriginal()
    {
        // saveload.pas:380-389: the new file name becomes the character's name.
        var directory = Path.Combine(Path.GetTempPath(), $"cok-menu-rename-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            var saves = new CreatedCharacterSaveService(directory);
            var character = CreateCharacter("Tika");
            character.MaximumHitPoints = 8;
            character.CurrentHitPoints = 8;
            saves.Save(character, "TIKA");
            character.CurrentHitPoints = 3;
            var party = new Party([character]);
            using var input = new StringReader("6\n1\nn\nTika2\n5\n");
            using var output = new StringWriter();
            var reader = new CharacterSaveReader();

            new ConsoleMainMenu((_, _, _) => throw new InvalidOperationException("Party save was not expected."), () => [], _ => throw new InvalidOperationException("Party load was not expected.")).Run(new(GameLoopPhase.MainMenu), party,
                new SystemRandom(new Random(1)), input, output, saves.Save, saves.Delete,
                () => reader.Discover(directory),
                (_, _) => throw new InvalidOperationException());

            Assert.Empty(party.Members);
            var original = reader.Read(directory, "TIKA", new(2), i => new(i + 1));
            var renamed = reader.Read(directory, "Tika2", new(3), i => new(i + 1));
            Assert.Equal("Tika", original.Identity.Name);
            Assert.Equal((byte)8, original.CurrentHitPoints);
            Assert.Equal("Tika2", renamed.Identity.Name);
            Assert.Equal((byte)3, renamed.CurrentHitPoints);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void ConfirmedNpcDropDeletesItsLegacyFilesAndReturnsToEmptyMenu()
    {
        // chargen.pas:195-201,857-879; saveload.pas:307-317.
        var directory = Path.Combine(Path.GetTempPath(), $"cok-menu-drop-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            var saves = new CreatedCharacterSaveService(directory);
            var npc = CreateCharacter("Ally");
            npc.Identity.SetNpc(0x80);
            saves.Save(npc, "ALLY");
            File.Move(Path.Combine(directory, "ALLY.who"), Path.Combine(directory, "ally.WHO"));
            File.WriteAllBytes(Path.Combine(directory, "ALLY.cok"), [1, 2]);
            File.WriteAllBytes(Path.Combine(directory, "OTHER.stf"), [3]);
            var party = new Party([npc]);
            using var input = new StringReader("6\n1\ny\ny\n5\n");
            using var output = new StringWriter();

            new ConsoleMainMenu((_, _, _) => throw new InvalidOperationException("Party save was not expected."), () => [], _ => throw new InvalidOperationException("Party load was not expected.")).Run(new(GameLoopPhase.MainMenu), party,
                new SystemRandom(new Random(1)), input, output, saves.Save, saves.Delete,
                () => [], (_, _) => throw new InvalidOperationException());

            Assert.Empty(party.Members);
            Assert.Null(party.Current);
            Assert.False(File.Exists(Path.Combine(directory, "ally.WHO")));
            Assert.False(File.Exists(Path.Combine(directory, "ALLY.stf")));
            Assert.False(File.Exists(Path.Combine(directory, "ALLY.sfx")));
            Assert.True(File.Exists(Path.Combine(directory, "ALLY.cok")));
            Assert.True(File.Exists(Path.Combine(directory, "OTHER.stf")));
            Assert.Contains("Ally was dropped from the party.", output.ToString());
            Assert.Contains("3. Load Saved Game", output.ToString());
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DropMenuDeletesSelectedCharactersLegacyFilesAfterBothConfirmations(bool npc)
    {
        // chargen.pas:857-879 and saveload.pas:307-317.
        var directory = Path.Combine(Path.GetTempPath(), $"cok-menu-drop-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            var saves = new CreatedCharacterSaveService(directory);
            var character = CreateCharacter("Tika");
            character.Identity.SetNpc(npc ? (byte)0x80 : (byte)0);
            saves.Save(character, "TIKA");
            File.WriteAllBytes(Path.Combine(directory, "TIKA.cok"), [1, 2]);
            File.WriteAllBytes(Path.Combine(directory, "OTHER.stf"), [3]);
            var party = new Party([character]);
            using var input = new StringReader("2\n1\ny\nn\n2\n1\ny\ny\n5\n");
            using var output = new StringWriter();

            new ConsoleMainMenu((_, _, _) => throw new InvalidOperationException("Party save was not expected."), () => [], _ => throw new InvalidOperationException("Party load was not expected.")).Run(new(GameLoopPhase.MainMenu), party,
                new SystemRandom(new Random(1)), input, output,
                (_, _, _) => throw new InvalidOperationException("Drop must not save."),
                saves.Delete, () => [], (_, _) => throw new InvalidOperationException());

            Assert.Empty(party.Members);
            Assert.Null(party.Current);
            Assert.False(File.Exists(Path.Combine(directory, "TIKA.who")));
            Assert.False(File.Exists(Path.Combine(directory, "TIKA.stf")));
            Assert.False(File.Exists(Path.Combine(directory, "TIKA.sfx")));
            Assert.True(File.Exists(Path.Combine(directory, "TIKA.cok")));
            Assert.True(File.Exists(Path.Combine(directory, "OTHER.stf")));
            Assert.Contains("Drop canceled; character remains in the party.", output.ToString());
            Assert.Contains("Tika was dropped from the party.", output.ToString());
            Assert.Contains("3. Load Saved Game", output.ToString());
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static Character CreateCharacter(string name) => new(
        new CharacterIdentity(new(1), name, Race.Human, CharacterClass.Fighter, 0, 0),
        new(), new());
}
