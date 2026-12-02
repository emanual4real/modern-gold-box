using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Game;
using ChampionsOfKrynn.Presentation.MainMenu;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class ConsoleCharacterModificationTests
{
    [Fact]
    public void MenuSelectsCharacterAndKeepsNameAbilityAndHitPointChanges()
    {
        // chargen.pas:189, 923-939, 1000-1105, 1131-1155.
        var first = CreateCharacter(1, "First");
        var second = CreateCharacter(2, "Second");
        var party = new Party([first, second]);
        using var output = new StringWriter();
        RunMenu(party, "3\n2\n1\na\n7\na\n8\n...\n8\nNew Name\nk\n9\ny\n", output);

        Assert.Same(second, party.Current);
        Assert.Equal("First", first.Identity.Name);
        Assert.Equal("New Name", second.Identity.Name);
        Assert.Equal(11, second.Abilities[Ability.Strength].Current);
        Assert.Equal(11, second.Abilities[Ability.Strength].Base);
        Assert.Equal(6, second.MaximumHitPoints);
        Assert.Equal(6, second.CurrentHitPoints);
        Assert.Equal(1, second.Runtime.Modified);
        Assert.Contains("Invalid name", output.ToString());
        Assert.Contains("Changes kept in the party", output.ToString());
    }

    [Theory]
    [InlineData("e\n")]
    [InlineData("")]
    public void CancelOrEndOfInputRestoresChanges(string ending)
    {
        // chargen.pas:1105-1125 restores abilities, name, and maximum HP.
        var character = CreateCharacter(1, "Before");
        var party = new Party([character]);
        using var output = new StringWriter();
        RunMenu(party, "3\n1\n1\na\n7\na\n8\nAfter\n" + ending, output);

        Assert.Equal("Before", character.Identity.Name);
        Assert.Equal(10, character.Abilities[Ability.Strength].Current);
        Assert.Equal(5, character.MaximumHitPoints);
        Assert.Equal(5, character.CurrentHitPoints);
        Assert.Equal(0, character.Runtime.Modified);
        Assert.Contains("Changes canceled.", output.ToString());
    }

    [Fact]
    public void IneligibleCharacterIsNotModified()
    {
        // chargen.pas:923-930 requires starting experience and no dual-class threshold.
        var character = CreateCharacter(1, "Veteran");
        character.Progression.Experience = 12345;
        using var output = new StringWriter();
        RunMenu(new Party([character]), "3\n1\n9\ny\n", output);

        Assert.Contains("Veteran can't be modified.", output.ToString());
        Assert.Equal(10, character.Abilities[Ability.Strength].Current);
        Assert.Equal(0, character.Runtime.Modified);
    }

    [Fact]
    public void ExceptionalStrengthAndHitPointBoundsAreApplied()
    {
        // chargen.pas:1034-1065, 1073-1086: Add applies race and HP maxima.
        var character = CreateCharacter(1, "Fighter");
        character.Abilities[Ability.Strength] = new(18, 18);
        character.MaximumHitPoints = 10;
        character.CurrentHitPoints = 10;
        using var output = new StringWriter();
        RunMenu(new Party([character]), "3\n1\n1\na\n7\na\nk\n9\ny\n", output);

        Assert.Equal(18, character.Abilities[Ability.Strength].Current);
        Assert.Equal(1, character.Progression.ExceptionalStrength);
        Assert.Equal(1, character.Progression.BaseExceptionalStrength);
        Assert.Equal(10, character.MaximumHitPoints);
    }

    [Fact]
    public void CancelingPartyPickerDoesNotChangeSelection()
    {
        // chargen.pas:923 returns when the character picker is canceled.
        var first = CreateCharacter(1, "First");
        var second = CreateCharacter(2, "Second");
        var party = new Party([first, second]);
        using var output = new StringWriter();
        RunMenu(party, "3\n\n9\ny\n", output);

        Assert.Same(first, party.Current);
        Assert.DoesNotContain("Modify First:", output.ToString());
    }

    private static Character CreateCharacter(int id, string name)
    {
        var character = new Character(
            new CharacterIdentity(new(id), name, Race.Human, CharacterClass.Fighter, 0, 0),
            new(), new())
        {
            MaximumHitPoints = 5,
            CurrentHitPoints = 5,
            Status = CreatureStatus.Okay,
        };
        foreach (var ability in Enum.GetValues<Ability>())
            character.Abilities[ability] = new(10, 10);
        character.Progression.Experience = 2001;
        character.Progression.SetClassLevel(2, 1);
        return character;
    }

    private static void RunMenu(Party party, string text, TextWriter output)
    {
        using var input = new StringReader(text);
        new ConsoleMainMenu((_, _, _) => throw new InvalidOperationException(), () => [], _ => throw new InvalidOperationException())
            .Run(new(GameLoopPhase.MainMenu), party, new SystemRandom(new Random(1)), input, output,
                (_, _, _) => throw new InvalidOperationException(),
                (_, _) => throw new InvalidOperationException(),
                () => [], (_, _) => throw new InvalidOperationException());
    }
}
