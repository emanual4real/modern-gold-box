using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Game;
using ChampionsOfKrynn.Presentation.Characters;
using ChampionsOfKrynn.Presentation.MainMenu;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class ConsoleCharacterCreationTests
{
    [Fact]
    public void MainMenuCreatesAndSelectsCharacterOnlyAfterConfirmation()
    {
        // chargen.pas:310-391,535-569,827-840: source choices and final confirmation.
        var party = new Party();
        var session = new GameLoopSession(GameLoopPhase.MainMenu);
        using var input = new StringReader("1\n7\n1\n2\n1\nTika\ny\n2\ny\n");
        using var output = new StringWriter();

        new ConsoleMainMenu().Run(session, party, new SystemRandom(new Random(1)), input, output);

        var character = Assert.Single(party.Members);
        Assert.Same(character, party.Current);
        Assert.Equal("Tika", character.Identity.Name);
        Assert.Equal(Race.Human, character.Identity.Race);
        Assert.Equal(CharacterClass.Fighter, character.Identity.CharacterClass);
        Assert.Equal(GameLoopPhase.Ended, session.Phase);
        Assert.Contains("Tika joined the party. Not saved.", output.ToString());
        Assert.Contains("Party: Tika", output.ToString());
        Assert.Contains("Characters are not saved. Exit anyway?", output.ToString());
    }

    [Fact]
    public void RefusingUnsavedExitReturnsToMenu()
    {
        using var input = new StringReader("1\n7\n1\n2\n1\nTika\ny\n2\nn\n2\ny\n");
        using var output = new StringWriter();
        var party = new Party();
        var session = new GameLoopSession(GameLoopPhase.MainMenu);

        new ConsoleMainMenu().Run(session, party, new SystemRandom(new Random(1)), input, output);

        Assert.Single(party.Members);
        Assert.Equal(2, output.ToString().Split("Characters are not saved. Exit anyway?").Length - 1);
        Assert.Equal(GameLoopPhase.Ended, session.Phase);
    }

    [Fact]
    public void CancellationAndRejectedConfirmationDoNotAddCharacter()
    {
        var party = new Party();
        var session = new GameLoopSession(GameLoopPhase.MainMenu);
        using var input = new StringReader("1\n0\n1\n7\n1\n2\n1\nTika\nn\n2\n");
        using var output = new StringWriter();

        new ConsoleMainMenu().Run(session, party, new SystemRandom(new Random(1)), input, output);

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
        Assert.Contains("Enter a name between 1 and 15 characters.", output.ToString());
    }
}
