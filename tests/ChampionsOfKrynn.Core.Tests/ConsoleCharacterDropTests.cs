using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Game;
using ChampionsOfKrynn.Presentation.MainMenu;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class ConsoleCharacterDropTests
{
    [Theory]
    [InlineData(false, true, "Tika bids you farewell.")]
    [InlineData(true, false, "You dump Tika out back.")]
    public void ConfirmedDropDeletesSelectedCharacterAndSelectsPredecessor(
        bool npc, bool inPlay, string farewell)
    {
        // chargen.pas:857-879,1242-1269: confirm twice, delete, and unlink.
        var first = CreateCharacter(1, "Tanis");
        var selected = CreateCharacter(2, "Tika");
        selected.Identity.SetNpc(npc ? (byte)0x80 : (byte)0);
        selected.InPlay = inPlay;
        var party = new Party([first, selected]);
        var deleted = new List<Character>();
        using var input = new StringReader("2\n2\ny\ny\n9\ny\n");
        using var output = new StringWriter();

        new ConsoleMainMenu((_, _, _) => throw new InvalidOperationException("Party save was not expected."), () => [], _ => throw new InvalidOperationException("Party load was not expected.")).Run(new(GameLoopPhase.MainMenu), party,
            new SystemRandom(new Random(1)), input, output,
            (_, _, _) => throw new InvalidOperationException("Drop must not save."),
            (character, stem) =>
            {
                Assert.Equal("TIKA", stem);
                deleted.Add(character);
            }, () => [], (_, _) => throw new InvalidOperationException());

        Assert.Equal([selected], deleted);
        Assert.Same(first, Assert.Single(party.Members));
        Assert.Same(first, party.Current);
        Assert.Contains(farewell, output.ToString());
    }

    [Theory]
    [InlineData("\n9\ny\n")]
    [InlineData("1\nn\n9\ny\n")]
    [InlineData("1\ny\nn\n9\ny\n")]
    [InlineData("1\ny\n")]
    public void CancellationNeverDeletesOrRemovesCharacter(string answers)
    {
        var character = CreateCharacter(1, "Tika");
        var party = new Party([character]);
        using var input = new StringReader("2\n" + answers);
        using var output = new StringWriter();
        new ConsoleMainMenu((_, _, _) => throw new InvalidOperationException("Party save was not expected."), () => [], _ => throw new InvalidOperationException("Party load was not expected.")).Run(new(GameLoopPhase.MainMenu), party,
            new SystemRandom(new Random(1)), input, output,
            (_, _, _) => throw new InvalidOperationException("Drop must not save."),
            (_, _) => throw new InvalidOperationException("Drop was not confirmed."),
            () => [], (_, _) => throw new InvalidOperationException());

        Assert.Same(character, Assert.Single(party.Members));
        Assert.Same(character, party.Current);
    }

    [Fact]
    public void DeletionFailureLeavesCharacterInParty()
    {
        var character = CreateCharacter(1, "Tika");
        var party = new Party([character]);
        using var input = new StringReader("2\n1\ny\ny\n9\ny\n");
        using var output = new StringWriter();
        new ConsoleMainMenu((_, _, _) => throw new InvalidOperationException("Party save was not expected."), () => [], _ => throw new InvalidOperationException("Party load was not expected.")).Run(new(GameLoopPhase.MainMenu), party,
            new SystemRandom(new Random(1)), input, output,
            (_, _, _) => throw new InvalidOperationException("Drop must not save."),
            (_, _) => throw new IOException("Access denied."),
            () => [], (_, _) => throw new InvalidOperationException());

        Assert.Same(character, Assert.Single(party.Members));
        Assert.Contains("Drop failed; character remains in the party: Access denied.", output.ToString());
        Assert.Contains("Some character save files may already have been deleted.", output.ToString());
    }

    private static Character CreateCharacter(int id, string name) => new(
        new CharacterIdentity(new(id), name, Race.Human, CharacterClass.Fighter, 0, 0),
        new(), new());
}
