using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Game;
using ChampionsOfKrynn.Formats.Characters;
using ChampionsOfKrynn.Presentation.MainMenu;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class ConsoleCharacterRemovalTests
{
    [Fact]
    public void RemovesSelectedAndLastMemberAfterSaving()
    {
        // chargen.pas:195-201,1242-1269: save the selected player and unlink it.
        var first = CreateCharacter(1, "Tanis");
        var second = CreateCharacter(2, "Tika");
        var party = new Party([first, second]);
        var saves = new List<string>();
        using var input = new StringReader("6\n2\n6\n1\n5\n");
        using var output = new StringWriter();
        new ConsoleMainMenu((_, _, _) => throw new InvalidOperationException("Party save was not expected."), () => [], _ => throw new InvalidOperationException("Party load was not expected.")).Run(new(GameLoopPhase.MainMenu), party,
            new SystemRandom(new Random(1)), input, output,
            (character, stem, overwrite) =>
            {
                Assert.False(overwrite);
                saves.Add(character.Identity.Name);
                return stem + ".who";
            }, (_, _) => throw new InvalidOperationException(),
            () => [], (_, _) => throw new InvalidOperationException());

        Assert.Equal(["Tika", "Tanis"], saves);
        Assert.Empty(party.Members);
        Assert.Null(party.Current);
        Assert.Contains("Party: Tanis", output.ToString());
        Assert.Contains("Tika was saved and removed from the party.", output.ToString());
        Assert.Contains("3. Load Saved Game", output.ToString());
    }

    [Fact]
    public void SaveFailureAfterRenameLeavesPartyAndNameUnchanged()
    {
        var first = CreateCharacter(1, "Tanis");
        var second = CreateCharacter(2, "Tika");
        var party = new Party([first, second]);
        var attempts = new List<(string Stem, string Name, bool Overwrite)>();
        using var input = new StringReader("6\n2\nn\nNewName\n9\ny\n");
        using var output = new StringWriter();
        new ConsoleMainMenu((_, _, _) => throw new InvalidOperationException("Party save was not expected."), () => [], _ => throw new InvalidOperationException("Party load was not expected.")).Run(new(GameLoopPhase.MainMenu), party,
            new SystemRandom(new Random(1)), input, output,
            (character, stem, overwrite) =>
            {
                attempts.Add((stem, character.Identity.Name, overwrite));
                if (stem == "TIKA") throw new CharacterSaveConflictException("Exists.");
                throw new IOException("Disk full.");
            }, (_, _) => throw new InvalidOperationException(),
            () => [], (_, _) => throw new InvalidOperationException());

        Assert.Equal([("TIKA", "Tika", false), ("NewName", "NewName", false)], attempts);
        Assert.Equal([first, second], party.Members);
        Assert.Same(first, party.Current);
        Assert.Equal("Tika", second.Identity.Name);
        Assert.Contains("Save failed; character remains in the party: Disk full.", output.ToString());
    }

    [Fact]
    public void DecliningOverwritePromptsForValidNameAndRetriesConflicts()
    {
        // saveload.pas:380-389: declining overwrite requests a new name and retries.
        var character = CreateCharacter(1, "Tika");
        var party = new Party([character]);
        var attempts = new List<(string Stem, string Name, bool Overwrite)>();
        using var input = new StringReader("6\n1\nn\nbad/name\nOther\nn\nNewName\n5\n");
        using var output = new StringWriter();
        new ConsoleMainMenu((_, _, _) => throw new InvalidOperationException("Party save was not expected."), () => [], _ => throw new InvalidOperationException("Party load was not expected.")).Run(new(GameLoopPhase.MainMenu), party,
            new SystemRandom(new Random(1)), input, output,
            (selected, stem, overwrite) =>
            {
                attempts.Add((stem, selected.Identity.Name, overwrite));
                if (stem is "TIKA" or "Other") throw new CharacterSaveConflictException("Exists.");
                return stem + ".who";
            }, (_, _) => throw new InvalidOperationException(),
            () => [], (_, _) => throw new InvalidOperationException());

        Assert.Equal(
            [("TIKA", "Tika", false), ("Other", "Other", false), ("NewName", "NewName", false)],
            attempts);
        Assert.Empty(party.Members);
        Assert.Equal("NewName", character.Identity.Name);
        Assert.Contains("Enter 1-8 ASCII", output.ToString());
        Assert.Contains("NewName was saved and removed from the party.", output.ToString());
    }

    [Fact]
    public void EndOfInputDuringRenameRestoresOriginalName()
    {
        var character = CreateCharacter(1, "Tika");
        var party = new Party([character]);
        using var input = new StringReader("6\n1\nn\nOther\nn\n");
        using var output = new StringWriter();
        new ConsoleMainMenu((_, _, _) => throw new InvalidOperationException("Party save was not expected."), () => [], _ => throw new InvalidOperationException("Party load was not expected.")).Run(new(GameLoopPhase.MainMenu), party,
            new SystemRandom(new Random(1)), input, output,
            (_, _, _) => throw new CharacterSaveConflictException("Exists."),
            (_, _) => throw new InvalidOperationException(),
            () => [], (_, _) => throw new InvalidOperationException());

        Assert.Same(character, Assert.Single(party.Members));
        Assert.Equal("Tika", character.Identity.Name);
        Assert.Contains("Removal canceled; character remains in the party.", output.ToString());
    }

    [Fact]
    public void CancelAndDecliningNonPlayerDropDoNotRemoveOrDelete()
    {
        var npc = CreateCharacter(1, "Ally");
        npc.Identity.SetNpc(0x80);
        var party = new Party([npc]);
        using var input = new StringReader("6\n\n6\n1\ny\nn\n9\ny\n");
        using var output = new StringWriter();
        new ConsoleMainMenu((_, _, _) => throw new InvalidOperationException("Party save was not expected."), () => [], _ => throw new InvalidOperationException("Party load was not expected.")).Run(new(GameLoopPhase.MainMenu), party,
            new SystemRandom(new Random(1)), input, output,
            (_, _, _) => throw new InvalidOperationException("Should not save."),
            (_, _) => throw new InvalidOperationException("Should not delete."),
            () => [], (_, _) => throw new InvalidOperationException());

        Assert.Same(npc, Assert.Single(party.Members));
        Assert.Contains("Drop canceled; character remains in the party.", output.ToString());
    }

    [Theory]
    [InlineData("n\n9\ny\n")]
    [InlineData("")]
    [InlineData("y\n")]
    public void FirstConfirmationRejectionOrEndOfInputDoesNotDropNpc(string answers)
    {
        // chargen.pas:864-875: both confirmations must succeed before deletion.
        var npc = CreateCharacter(1, "Ally");
        npc.Identity.SetNpc(0x80);
        var party = new Party([npc]);
        using var input = new StringReader("6\n1\n" + answers);
        using var output = new StringWriter();
        new ConsoleMainMenu((_, _, _) => throw new InvalidOperationException("Party save was not expected."), () => [], _ => throw new InvalidOperationException("Party load was not expected.")).Run(new(GameLoopPhase.MainMenu), party,
            new SystemRandom(new Random(1)), input, output,
            (_, _, _) => throw new InvalidOperationException("Should not save."),
            (_, _) => throw new InvalidOperationException("Should not delete."),
            () => [], (_, _) => throw new InvalidOperationException());

        Assert.Same(npc, Assert.Single(party.Members));
        Assert.Contains("Drop canceled; character remains in the party.", output.ToString());
    }

    [Fact]
    public void DeleteFailureLeavesNpcInPartyAndReportsPossiblePartialDeletion()
    {
        var npc = CreateCharacter(1, "Ally");
        npc.Identity.SetNpc(0x80);
        var party = new Party([npc]);
        using var input = new StringReader("6\n1\ny\ny\n9\ny\n");
        using var output = new StringWriter();
        new ConsoleMainMenu((_, _, _) => throw new InvalidOperationException("Party save was not expected."), () => [], _ => throw new InvalidOperationException("Party load was not expected.")).Run(new(GameLoopPhase.MainMenu), party,
            new SystemRandom(new Random(1)), input, output,
            (_, _, _) => throw new InvalidOperationException("Should not save."),
            (_, _) => throw new IOException("Access denied."),
            () => [], (_, _) => throw new InvalidOperationException());

        Assert.Same(npc, Assert.Single(party.Members));
        Assert.Contains("Drop failed; character remains in the party: Access denied.", output.ToString());
        Assert.Contains("Some character save files may already have been deleted.", output.ToString());
    }

    private static Character CreateCharacter(int id, string name) => new(
        new CharacterIdentity(new(id), name, Race.Human, CharacterClass.Fighter, 0, 0),
        new(), new());
}
