using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Game;
using ChampionsOfKrynn.Console.Characters;
using ChampionsOfKrynn.Console.MainMenu;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class ConsoleCharacterCreationTests
{
    [Fact]
    public void MainMenuCreatesAndSavesCharacterWithoutAddingToParty()
    {
        // chargen.pas:310-391,535-569,827-840: source choices and final confirmation.
        var party = new Party();
        var session = new GameLoopSession(GameLoopPhase.MainMenu);
        using var input = new StringReader("1\n7\n1\n2\n1\nTika\ny\n5\ny\n");
        using var output = new StringWriter();

        new ConsoleMainMenu((_, _, _) => throw new InvalidOperationException("Party save was not expected."), () => [], _ => throw new InvalidOperationException("Party load was not expected.")).Run(session, party, new SystemRandom(new Random(1)), input, output,
            (_, stem, _) => stem + ".who", (_, _) => throw new InvalidOperationException(),
            () => [], (_, _) => throw new InvalidOperationException());

        Assert.Empty(party.Members);
        Assert.Null(party.Current);
        Assert.Equal(GameLoopPhase.Ended, session.Phase);
        Assert.Contains("Saved Tika to TIKA.who.", output.ToString());
        Assert.DoesNotContain("Save file name", output.ToString());
        Assert.Contains(
            "Tika was saved. Use Add Character to Party to join.",
            output.ToString());
        Assert.DoesNotContain("Party: Tika", output.ToString());
    }

    [Fact]
    public void RefusingExitReturnsToMenu()
    {
        using var input = new StringReader("1\n7\n1\n2\n1\nTika\ny\n9\nn\n9\ny\n");
        using var output = new StringWriter();
        var party = new Party(
        [
            new(
                new(
                    new(1),
                    "Existing",
                    Race.Human,
                    CharacterClass.Fighter,
                    0,
                    0),
                new(),
                new()),
        ]);
        var session = new GameLoopSession(GameLoopPhase.MainMenu);

        new ConsoleMainMenu((_, _, _) => throw new InvalidOperationException("Party save was not expected."), () => [], _ => throw new InvalidOperationException("Party load was not expected.")).Run(session, party, new SystemRandom(new Random(1)), input, output,
            (_, stem, _) => stem + ".who", (_, _) => throw new InvalidOperationException(),
            () => [], (_, _) => throw new InvalidOperationException());

        Assert.Single(party.Members);
        Assert.Equal(2, output.ToString().Split("Exit to DOS? (y/n)").Length - 1);
        Assert.Equal(GameLoopPhase.Ended, session.Phase);
    }

    [Fact]
    public void CancellationAndRejectedConfirmationDoNotAddCharacter()
    {
        var party = new Party();
        var session = new GameLoopSession(GameLoopPhase.MainMenu);
        using var input = new StringReader("1\n0\n1\n7\n1\n2\n1\nTika\nn\n5\n");
        using var output = new StringWriter();

        new ConsoleMainMenu((_, _, _) => throw new InvalidOperationException("Party save was not expected."), () => [], _ => throw new InvalidOperationException("Party load was not expected.")).Run(session, party, new SystemRandom(new Random(1)), input, output,
            (_, _, _) => throw new InvalidOperationException("Should not save a cancelled character."),
            (_, _) => throw new InvalidOperationException(),
            () => [], (_, _) => throw new InvalidOperationException());

        Assert.Empty(party.Members);
        Assert.Null(party.Current);
        Assert.Equal(GameLoopPhase.Ended, session.Phase);
    }

    [Fact]
    public void DwarfClericUsesReorxAndNeutralAlignmentChoices()
    {
        // chargen.pas:469-501,525-551: dwarves pick deity 6 and filter alignments.
        using var input = new StringReader("4\n1\n1\n1\n1\nDwarf\ny\n");
        using var output = new StringWriter();

        var character = new ConsoleCharacterCreation().Create(
            new(1), new SystemRandom(new Random(2)), input, output);

        Assert.NotNull(character);
        Assert.Equal((sbyte)6, character.Identity.Deity);
        Assert.Equal((sbyte)1, character.Identity.Alignment);
        Assert.Contains("1. Reorx", output.ToString());
        Assert.DoesNotContain("Paladine", output.ToString());
    }

    [Fact]
    public void InvalidChoicesAndNamesAreRetriedAndEofCancels()
    {
        using var input = new StringReader("99\n7\n1\n2\n1\n\nA name that is too long\n");
        using var output = new StringWriter();

        var character = new ConsoleCharacterCreation().Create(
            new(1), new SystemRandom(new Random(3)), input, output);

        Assert.Null(character);
        Assert.Contains("Invalid selection.", output.ToString());
        Assert.Contains("Enter 1-15 Latin-1 characters", output.ToString());
    }

    [Fact]
    public void SaveFailureDoesNotAddCharacterOrPromptForAnotherFilename()
    {
        using var input = new StringReader("1\n7\n1\n2\n1\nTika\ny\n5\n");
        using var output = new StringWriter();
        var party = new Party();
        var attempts = new List<string>();
        new ConsoleMainMenu((_, _, _) => throw new InvalidOperationException("Party save was not expected."), () => [], _ => throw new InvalidOperationException("Party load was not expected.")).Run(new(GameLoopPhase.MainMenu), party,
            new SystemRandom(new Random(1)), input, output, (_, stem, _) =>
            {
                attempts.Add(stem);
                throw new IOException("Already exists.");
            }, (_, _) => throw new InvalidOperationException(), () => [], (_, _) => throw new InvalidOperationException());

        Assert.Equal(["TIKA"], attempts);
        Assert.Empty(party.Members);
        Assert.Contains("Save failed: Already exists.", output.ToString());
        Assert.DoesNotContain("Save file name", output.ToString());
    }

    [Theory]
    [InlineData("Tika Waylan", "TIKAWAYL")]
    [InlineData("A.B-C_D", "AB-C_D")]
    public void FilenameIsDerivedFromCharacterName(string name, string expectedStem)
    {
        using var input = new StringReader(
            $"1\n7\n1\n2\n1\n{name}\ny\n5\n");
        using var output = new StringWriter();
        var party = new Party();
        string? actualStem = null;
        new ConsoleMainMenu((_, _, _) => throw new InvalidOperationException("Party save was not expected."), () => [], _ => throw new InvalidOperationException("Party load was not expected.")).Run(new(GameLoopPhase.MainMenu), party,
            new SystemRandom(new Random(1)), input, output,
            (_, stem, _) => { actualStem = stem; return stem + ".who"; },
            (_, _) => throw new InvalidOperationException(),
            () => [], (_, _) => throw new InvalidOperationException());

        Assert.Equal(expectedStem, actualStem);
        Assert.Empty(party.Members);
    }

    [Fact]
    public void FullPartyDoesNotPreventSavingCharacter()
    {
        var members = Enumerable.Range(1, Party.MaximumMembers).Select(id =>
        {
            var character = new Character(
                new CharacterIdentity(new(id), $"Member{id}", Race.Human, CharacterClass.Fighter, 0, 0),
                new(), new());
            character.Identity.SetNpc(0x80);
            return character;
        });
        var party = new Party(members);
        using var input = new StringReader("1\n7\n1\n2\n1\nTika\ny\n9\ny\n");
        using var output = new StringWriter();
        var saved = false;
        new ConsoleMainMenu((_, _, _) => throw new InvalidOperationException("Party save was not expected."), () => [], _ => throw new InvalidOperationException("Party load was not expected.")).Run(new(GameLoopPhase.MainMenu), party,
            new SystemRandom(new Random(1)), input, output, (_, stem, _) =>
            {
                saved = true;
                return stem + ".who";
            }, (_, _) => throw new InvalidOperationException(), () => [], (_, _) => throw new InvalidOperationException());

        Assert.True(saved);
        Assert.Equal(Party.MaximumMembers, party.Members.Count);
        Assert.Contains(
            "Tika was saved. Use Add Character to Party to join.",
            output.ToString());
    }

    [Fact]
    public void NonLatin1NameIsRejectedBeforeCreation()
    {
        using var input = new StringReader("7\n1\n2\n1\nHero😀\n!!!\nTika\ny\n");
        using var output = new StringWriter();
        var character = new ConsoleCharacterCreation().Create(
            new(1), new SystemRandom(new Random(3)), input, output);

        Assert.Equal("Tika", character!.Identity.Name);
        Assert.Equal(2, output.ToString().Split("Enter 1-15 Latin-1 characters").Length - 1);
    }
}
