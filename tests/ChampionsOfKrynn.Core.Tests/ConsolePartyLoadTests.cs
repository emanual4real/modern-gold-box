using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Game;
using ChampionsOfKrynn.Presentation.MainMenu;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class ConsolePartyLoadTests
{
    [Fact]
    public void LoadsOnlyListedSlotAndShowsPopulatedPartyMenu()
    {
        // saveload.pas:641-650: offer only existing A-J slots.
        var saved = new CampSession(new Party([CreateCharacter()]));
        var requested = new List<char>();
        using var input = new StringReader("3\nZ\nb\n9\ny\n");
        using var output = new StringWriter();
        var result = new ConsoleMainMenu(
            (_, _, _) => throw new InvalidOperationException(),
            () => ['A', 'B'],
            slot => { requested.Add(slot); return saved; })
            .Run(new(GameLoopPhase.MainMenu), new Party(), new SystemRandom(new Random(1)), input, output,
                (_, _, _) => throw new InvalidOperationException(), (_, _) => throw new InvalidOperationException(),
                () => [], (_, _) => throw new InvalidOperationException());

        Assert.Equal(['B'], requested);
        Assert.Same(saved, result);
        Assert.Contains("Choose a listed saved game.", output.ToString());
        Assert.Contains("Loaded party save B.", output.ToString());
        Assert.Contains("Party: Tika", output.ToString());
        Assert.Contains("6. Remove Character from Party", output.ToString());
    }

    [Fact]
    public void CancelAndLoadFailureLeaveTheEmptySessionUnchanged()
    {
        var party = new Party();
        var calls = 0;
        using var input = new StringReader("3\n\n3\n1\n5\n");
        using var output = new StringWriter();
        var result = new ConsoleMainMenu(
            (_, _, _) => throw new InvalidOperationException(),
            () => ['A'],
            _ => { calls++; throw new IOException("Broken save."); })
            .Run(new(GameLoopPhase.MainMenu), party, new SystemRandom(new Random(1)), input, output,
                (_, _, _) => throw new InvalidOperationException(), (_, _) => throw new InvalidOperationException(),
                () => [], (_, _) => throw new InvalidOperationException());

        Assert.Equal(1, calls);
        Assert.Same(party, result.Party);
        Assert.Empty(party.Members);
        Assert.Contains("Load failed: Broken save.", output.ToString());
        Assert.DoesNotContain("Loaded party save", output.ToString());
    }

    [Fact]
    public void DiscoveryFailureIsReported()
    {
        using var input = new StringReader("3\n5\n");
        using var output = new StringWriter();
        new ConsoleMainMenu(
            (_, _, _) => throw new InvalidOperationException(),
            () => throw new UnauthorizedAccessException("Access denied."),
            _ => throw new InvalidOperationException())
            .Run(new(GameLoopPhase.MainMenu), new Party(), new SystemRandom(new Random(1)), input, output,
                (_, _, _) => throw new InvalidOperationException(), (_, _) => throw new InvalidOperationException(),
                () => [], (_, _) => throw new InvalidOperationException());

        Assert.Contains("Load failed: Access denied.", output.ToString());
    }

    private static Character CreateCharacter() => new(
        new CharacterIdentity(new(1), "Tika", Race.Human, CharacterClass.Fighter, 0, 0),
        new(), new());
}
