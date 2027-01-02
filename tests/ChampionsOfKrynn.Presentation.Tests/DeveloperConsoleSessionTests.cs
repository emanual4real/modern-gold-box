using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Developer;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Presentation.Developer;

namespace ChampionsOfKrynn.Presentation.Tests;

// Developer tool tests: the console is port-only tooling, gated like cmpStr
// (modeinit.pas:10), so these cover console behavior, not Pascal behavior.
public sealed class DeveloperConsoleSessionTests
{
    [Fact]
    public void TypingIsIgnoredWhileClosedAndToggleCharactersNeverReachInput()
    {
        var console = Create(out _);

        console.Type('x');
        Assert.Equal(string.Empty, console.Input);

        console.Open();
        Type(console, "`a~b\tc");

        Assert.Equal("abc", console.Input);
    }

    [Fact]
    public void InputIsLimitedAndBackspaceRemovesTheLastCharacter()
    {
        var console = Create(out _);
        console.Open();

        Type(console, new string('a', DeveloperConsoleSession.MaximumInputLength + 5));
        Assert.Equal(DeveloperConsoleSession.MaximumInputLength, console.Input.Length);

        console.ClearInput();
        Type(console, "ab");
        console.Backspace();
        Assert.Equal("a", console.Input);
    }

    [Fact]
    public void SubmitEchoesTheCommandAndItsResult()
    {
        var console = Create(out var party);
        console.Open();

        Type(console, "set 1 xp 500");
        var result = console.Submit();

        Assert.NotNull(result);
        Assert.True(result.Changed);
        Assert.Equal(500, party.Members[0].Progression.Experience);
        Assert.Equal(1, console.ChangeCount);
        Assert.Contains("> set 1 xp 500", console.Scrollback);
        Assert.Equal(string.Empty, console.Input);
    }

    [Fact]
    public void FailedCommandsAreShownAndDoNotCountAsChanges()
    {
        var console = Create(out _);
        console.Open();

        Type(console, "frobnicate");
        var result = console.Submit();

        Assert.NotNull(result);
        Assert.False(result.Succeeded);
        Assert.Equal(0, console.ChangeCount);
        Assert.Contains(console.Scrollback, line => line.Contains("Unknown command"));
    }

    [Fact]
    public void MissingPartyReportsTheUnavailableMessage()
    {
        var console = new DeveloperConsoleSession(
            new DeveloperCommandExecutor(new BaseItemCatalog([])),
            () => null,
            "Not in combat.");
        console.Open();

        Type(console, "party");
        var result = console.Submit();

        Assert.NotNull(result);
        Assert.False(result.Succeeded);
        Assert.Equal("Not in combat.", console.Scrollback[^1]);
    }

    [Fact]
    public void HistoryRecallsCommandsAndRestoresTheDraft()
    {
        var console = Create(out _);
        console.Open();
        Submit(console, "party");
        Submit(console, "show 1");
        Submit(console, "show 1");

        Assert.Equal(["party", "show 1"], console.History);

        Type(console, "dra");
        console.HistoryPrevious();
        Assert.Equal("show 1", console.Input);
        console.HistoryPrevious();
        Assert.Equal("party", console.Input);
        console.HistoryPrevious();
        Assert.Equal("party", console.Input);
        console.HistoryNext();
        Assert.Equal("show 1", console.Input);
        console.HistoryNext();
        Assert.Equal("dra", console.Input);
    }

    [Fact]
    public void ClearAndCloseAreHandledByTheConsole()
    {
        var console = Create(out _);
        console.Open();
        Submit(console, "party");

        Submit(console, "clear");
        Assert.Empty(console.Scrollback);

        Submit(console, "close");
        Assert.False(console.IsOpen);
    }

    [Fact]
    public void VisibleLinesWrapAndScrollWithinBounds()
    {
        var console = Create(out _);
        console.Open();
        Submit(console, "clear");
        for (var index = 0; index < 5; index++)
        {
            Submit(console, $"show {index + 1}");
        }

        var bottom = console.VisibleLines(3, 40);
        Assert.Equal(3, bottom.Count);
        Assert.Equal("Party position must be 1 to 2.", bottom[^1]);

        console.ScrollUp(100);
        var top = console.VisibleLines(3, 40);
        Assert.Equal("> show 1", top[0]);

        console.ScrollDown(100);
        Assert.Equal(0, console.ScrollOffset);
    }

    [Fact]
    public void WrapBreaksAtSpacesOrHardSplitsLongWords()
    {
        Assert.Equal(
            ["alpha beta", "gamma"],
            DeveloperConsoleSession.Wrap("alpha beta gamma", 10));
        Assert.Equal(
            ["abcdefghij", "klm"],
            DeveloperConsoleSession.Wrap("abcdefghijklm", 10));
        Assert.Equal([string.Empty], DeveloperConsoleSession.Wrap(string.Empty, 10));
    }

    [Fact]
    public void InputLineShowsTheTailOfLongInput()
    {
        var console = Create(out _);
        console.Open();
        Type(console, "give 1 item 18 plus 2");

        Assert.Equal("> give 1 item 18 plus 2", console.InputLine(40));
        Assert.Equal("m 18 plus 2", console.InputLine(12));
    }

    private static DeveloperConsoleSession Create(out Party party)
    {
        var created = new Party(
        [
            CreateCharacter(1, "Tanis", CharacterClass.Fighter),
            CreateCharacter(2, "Laurana", CharacterClass.Fighter),
        ]);
        party = created;
        return new DeveloperConsoleSession(
            new DeveloperCommandExecutor(new BaseItemCatalog([])),
            () => created);
    }

    private static Character CreateCharacter(int id, string name, CharacterClass characterClass)
    {
        var character = new Character(
            new(new(id), name, Race.Human, characterClass, 0, 0),
            new(),
            new());
        foreach (var ability in Enum.GetValues<Ability>())
        {
            character.Abilities[ability] = new(10, 10);
        }

        character.Progression.SetClassLevel((int)characterClass, 1);
        character.MaximumHitPoints = 10;
        character.CurrentHitPoints = 10;
        return character;
    }

    private static void Type(DeveloperConsoleSession console, string text)
    {
        foreach (var character in text)
        {
            console.Type(character);
        }
    }

    private static void Submit(DeveloperConsoleSession console, string text)
    {
        console.ClearInput();
        Type(console, text);
        console.Submit();
    }
}
