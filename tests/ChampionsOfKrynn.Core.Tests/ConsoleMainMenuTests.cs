using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Game;
using ChampionsOfKrynn.Presentation.MainMenu;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class ConsoleMainMenuTests
{
    [Fact]
    public void EmptyAndUnreadableSaveListsReturnToMainMenu()
    {
        using var input = new StringReader("2\n2\n5\n");
        using var output = new StringWriter();
        var calls = 0;
        var party = new Party();
        new ConsoleMainMenu((_, _, _) => throw new InvalidOperationException("Party save was not expected."), () => [], _ => throw new InvalidOperationException("Party load was not expected.")).Run(new(GameLoopPhase.MainMenu), party,
            new SystemRandom(new Random(1)), input, output,
            (_, _, _) => throw new InvalidOperationException(),
            (_, _) => throw new InvalidOperationException(),
            () => ++calls == 1 ? [] : throw new UnauthorizedAccessException("Access denied."),
            (_, _) => throw new InvalidOperationException());

        Assert.Empty(party.Members);
        Assert.Contains(string.Join(Environment.NewLine,
            "1. Create New Character", "2. Add Character to Party", "3. Load Saved Game",
            "4. Initialize Mouse/Joystick", "5. Exit to DOS"), output.ToString());
        Assert.Contains("No saved characters found.", output.ToString());
        Assert.Contains("Could not list saved characters: Access denied.", output.ToString());
    }

    [Fact]
    public void InvalidSelectionsLoadErrorsAndPartyRejectionsAreReported()
    {
        using var input = new StringReader("2\n99\n1\n2\n\n5\n");
        using var output = new StringWriter();
        var party = new Party();
        new ConsoleMainMenu((_, _, _) => throw new InvalidOperationException("Party save was not expected."), () => [], _ => throw new InvalidOperationException("Party load was not expected.")).Run(new(GameLoopPhase.MainMenu), party,
            new SystemRandom(new Random(1)), input, output,
            (_, _, _) => throw new InvalidOperationException(),
            (_, _) => throw new InvalidOperationException(),
            () => ["BAD", "DUPLICAT"],
            (_, stem) => stem == "BAD"
                ? throw new FormatException("Invalid character record.")
                : PartyAdditionFailure.Duplicate);

        Assert.Empty(party.Members);
        Assert.Contains("Choose a listed save.", output.ToString());
        Assert.Contains("Could not load BAD: Invalid character record.", output.ToString());
        Assert.Contains("Character could not join the party: Duplicate.", output.ToString());
    }

    [Fact]
    public void UnimplementedOptionsReportThatTheyAreUnavailable()
    {
        using var input = new StringReader("3\n4\n5\n");
        using var output = new StringWriter();
        var session = new GameLoopSession(GameLoopPhase.MainMenu);
        new ConsoleMainMenu((_, _, _) => throw new InvalidOperationException("Party save was not expected."), () => [], _ => throw new InvalidOperationException("Party load was not expected.")).Run(session, new Party(),
            new SystemRandom(new Random(1)), input, output,
            (_, _, _) => throw new InvalidOperationException(),
            (_, _) => throw new InvalidOperationException(),
            () => [], (_, _) => throw new InvalidOperationException());

        Assert.Contains("No saved games found.", output.ToString());
        Assert.Contains("Initialize Mouse/Joystick is not yet available.", output.ToString());
        Assert.Equal(GameLoopPhase.Ended, session.Phase);
    }

    [Fact]
    public void PartyMenuPlaceholdersRemainUnavailable()
    {
        var character = new Character(
            new CharacterIdentity(new(1), "Tika", Race.Human, CharacterClass.Fighter, 0, 0),
            new(), new());
        var party = new Party([character]);
        using var input = new StringReader("8\n9\ny\n");
        using var output = new StringWriter();
        new ConsoleMainMenu((_, _, _) => throw new InvalidOperationException("Party save was not expected."), () => [], _ => throw new InvalidOperationException("Party load was not expected.")).Run(new(GameLoopPhase.MainMenu), party,
            new SystemRandom(new Random(1)), input, output,
            (_, _, _) => throw new InvalidOperationException(),
            (_, _) => throw new InvalidOperationException(),
            () => [], (_, _) => throw new InvalidOperationException());

        foreach (var label in new[] {
            "Begin Adventuring",
        })
        {
            Assert.Contains($"{label} is not yet available.", output.ToString());
        }
        // chargen.pas:147-148: no training entries without a training mask.
        Assert.DoesNotContain("Train Character", output.ToString());
        Assert.DoesNotContain("Knight Change Classes", output.ToString());
        Assert.Same(character, Assert.Single(party.Members));
    }

    // chargen.pas:147-148 enables Train and Knight while the training mask is
    // non-zero, and chargen.pas:1707 trains only the classes in its low byte.
    // A level-2 Fighter needs 4001 for level 3 (gdconsts.pas:1048).
    [Fact]
    public void TrainingMaskAddsTrainAndKnightEntries()
    {
        var character = new Character(
            new CharacterIdentity(new(1), "Tika", Race.Human, CharacterClass.Fighter, 0, 0),
            new(), new());
        character.Abilities[Ability.Constitution] = new(14, 14);
        character.Progression.SetClassLevel(2, 2);
        character.Progression.Experience = 4001;
        var session = new GameLoopSession(GameLoopPhase.MainMenu) { TrainingMask = 0x0108 };
        using var input = new StringReader("4\n1\ny\n11\ny\n");
        using var output = new StringWriter();
        new ConsoleMainMenu((_, _, _) => throw new InvalidOperationException(), () => [], _ => throw new InvalidOperationException())
            .Run(session, new Party([character]), new SystemRandom(new Random(1)), input, output,
                (_, _, _) => throw new InvalidOperationException(),
                (_, _) => throw new InvalidOperationException(),
                () => [], (_, _) => throw new InvalidOperationException());

        Assert.Contains(string.Join(Environment.NewLine,
            "3. Modify Character", "4. Train Character", "5. Knight Change Classes",
            "6. View Character"), output.ToString());
        Assert.Contains("11. Exit to DOS", output.ToString());
        Assert.Contains("    a level 3 Fighter", output.ToString());
        Assert.Equal(3, character.Progression.ClassLevels[2]);
        Assert.Equal(GameLoopPhase.Ended, session.Phase);
    }

    // chargen.pas:191 and 1940-1954: a level-3 Crown knight with 12000
    // experience (gdconsts.pas:1054) and the swordReq scores may change.
    [Fact]
    public void KnightEntryPromotesAQualifiedKnight()
    {
        var knight = new Character(
            new CharacterIdentity(new(1), "Sturm", Race.Human, CharacterClass.Knight, 0, 0) { KnightOrder = 1 },
            new(), new());
        byte[] swordRequirements = [12, 9, 13, 9, 10, 3];
        for (var index = 0; index < 6; index++)
            knight.Abilities[(Ability)index] = new(swordRequirements[index], swordRequirements[index]);
        knight.Progression.SetClassLevel(7, 3);
        knight.Progression.Experience = 12000;
        using var input = new StringReader("5\n1\nC\n11\ny\n");
        using var output = new StringWriter();
        new ConsoleMainMenu((_, _, _) => throw new InvalidOperationException(), () => [], _ => throw new InvalidOperationException())
            .Run(new(GameLoopPhase.MainMenu) { TrainingMask = 1 }, new Party([knight]),
                new SystemRandom(new Random(1)), input, output,
                (_, _, _) => throw new InvalidOperationException(),
                (_, _) => throw new InvalidOperationException(),
                () => [], (_, _) => throw new InvalidOperationException());

        Assert.Equal(2, knight.Identity.KnightOrder);
    }

    [Fact]
    public void ViewCharacterSelectsMemberAndDisplaysSheet()
    {
        // chargen.pas:192-193 and viewchar.pas:148-207, 321-339, 1186-1209.
        var first = new Character(
            new CharacterIdentity(new(1), "Tika", Race.Human, CharacterClass.Fighter, 0, 0),
            new(), new());
        var second = new Character(
            new CharacterIdentity(new(2), "Manny", Race.Human, CharacterClass.Fighter, 0, 0),
            new(), new()) { CurrentHitPoints = 7, MaximumHitPoints = 12 };
        var party = new Party([first, second]);
        using var input = new StringReader("4\n99\n2\n\n9\ny\n");
        using var output = new StringWriter();
        new ConsoleMainMenu((_, _, _) => throw new InvalidOperationException(), () => [], _ => throw new InvalidOperationException())
            .Run(new(GameLoopPhase.MainMenu), party, new SystemRandom(new Random(1)), input, output,
                (_, _, _) => throw new InvalidOperationException(),
                (_, _) => throw new InvalidOperationException(),
                () => [], (_, _) => throw new InvalidOperationException());

        Assert.Contains("Choose a party member.", output.ToString());
        Assert.Contains("Manny", output.ToString());
        Assert.Contains("HP: 7/12", output.ToString());
        Assert.Contains("AC and THAC0 shown above are base values", output.ToString());
        Assert.Contains("I for items", output.ToString());
        Assert.Same(second, party.Current);
        Assert.Equal(2, party.Members.Count);
    }

    [Fact]
    public void CancelingViewLeavesSelectionUnchanged()
    {
        // viewchar.pas:1186-1209: exiting the picker does not open the sheet.
        var character = new Character(
            new CharacterIdentity(new(1), "Tika", Race.Human, CharacterClass.Fighter, 0, 0),
            new(), new());
        var party = new Party([character]);
        using var input = new StringReader("4\n\n9\ny\n");
        using var output = new StringWriter();
        new ConsoleMainMenu((_, _, _) => throw new InvalidOperationException(), () => [], _ => throw new InvalidOperationException())
            .Run(new(GameLoopPhase.MainMenu), party, new SystemRandom(new Random(1)), input, output,
                (_, _, _) => throw new InvalidOperationException(),
                (_, _) => throw new InvalidOperationException(),
                () => [], (_, _) => throw new InvalidOperationException());

        Assert.DoesNotContain("I for items", output.ToString());
        Assert.Same(character, party.Current);
    }
}
