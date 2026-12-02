using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Game;
using ChampionsOfKrynn.Formats.Characters;
using ChampionsOfKrynn.Presentation.MainMenu;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class ConsolePartySaveTests
{
    [Fact]
    public void SavePromptsForValidSlotAndConfirmsOverwrite()
    {
        // saveload.pas:759-762: save slots are A through J and can be canceled.
        var party = CreateParty();
        var attempts = new List<(char Slot, bool Overwrite)>();
        using var input = new StringReader("7\nk\nb\nn\n7\nb\ny\n9\ny\n");
        using var output = new StringWriter();
        new ConsoleMainMenu((selected, slot, overwrite) =>
        {
            Assert.Same(party, selected.Party);
            attempts.Add((slot, overwrite));
            if (!overwrite) throw new PartySaveConflictException("Occupied.");
            return "SAVGAMB.COK";
        }, () => [], _ => throw new InvalidOperationException()).Run(
            new(GameLoopPhase.MainMenu), party, new SystemRandom(new Random(1)), input, output,
            (_, _, _) => throw new InvalidOperationException(), (_, _) => throw new InvalidOperationException(),
            () => [], (_, _) => throw new InvalidOperationException());

        Assert.Equal([('B', false), ('B', false), ('B', true)], attempts);
        Assert.Contains("Choose a save slot from A through J.", output.ToString());
        Assert.Contains("Save canceled.", output.ToString());
        Assert.Contains("Saved party to SAVGAMB.COK.", output.ToString());
        Assert.Single(party.Members);
    }

    [Fact]
    public void CancelAndSaveErrorReturnToMenuWithoutChangingParty()
    {
        var party = CreateParty();
        var calls = 0;
        using var input = new StringReader("7\n\n7\nA\n9\ny\n");
        using var output = new StringWriter();
        new ConsoleMainMenu((_, _, _) =>
        {
            calls++;
            throw new IOException("Disk full.");
        }, () => [], _ => throw new InvalidOperationException()).Run(
            new(GameLoopPhase.MainMenu), party, new SystemRandom(new Random(1)), input, output,
            (_, _, _) => throw new InvalidOperationException(), (_, _) => throw new InvalidOperationException(),
            () => [], (_, _) => throw new InvalidOperationException());

        Assert.Equal(1, calls);
        Assert.Single(party.Members);
        Assert.Contains("Save failed: Disk full.", output.ToString());
    }

    private static Party CreateParty() => new([
        new Character(new CharacterIdentity(new(1), "Tika", Race.Human, CharacterClass.Fighter, 0, 0),
            new(), new())
    ]);
}
