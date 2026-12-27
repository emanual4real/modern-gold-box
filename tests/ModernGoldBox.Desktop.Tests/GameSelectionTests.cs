using ModernGoldBox.Desktop;

namespace ModernGoldBox.Desktop.Tests;

public sealed class GameSelectionTests : IDisposable
{
    // A game that is listed but cannot be played yet.
    private static readonly GameEntry Unfinished = new("unfinished", "unf", "Unfinished", Playable: false);

    private readonly string root = Directory.CreateTempSubdirectory().FullName;

    public void Dispose() => Directory.Delete(root, recursive: true);

    [Theory]
    [InlineData("cok")]
    [InlineData("Champions-Of-Krynn")]
    public void FindsAGameByShortNameOrId(string name) =>
        Assert.Equal(GameCatalog.ChampionsOfKrynn, GameCatalog.Find(name));

    [Fact]
    public void ListsPoolOfRadianceAsNotYetPlayable() =>
        Assert.False(GameCatalog.Find("por").Playable);

    [Fact]
    public void RefusesAnUnknownGame() =>
        Assert.Throws<ArgumentException>(() => GameCatalog.Find("nope"));

    [Fact]
    public void ListsOnlyGamesWhoseContentExistsRelativeToTheSettings()
    {
        Directory.CreateDirectory(Path.Combine(root, "dkk"));
        var settings = Path.Combine(root, "appsettings.json");
        File.WriteAllText(settings, """
            { "gameContent": { "champions-of-krynn": "missing", "death-knights-of-krynn": "dkk" } }
            """);

        var game = Assert.Single(GameCatalog.Configured(settings));

        Assert.Equal(GameCatalog.DeathKnightsOfKrynn.Id, game.Id);
        Assert.Equal(Path.Combine(root, "dkk"), game.ContentDirectory);
    }

    [Fact]
    public void ListsChampionsWhenNothingIsConfigured() =>
        Assert.Equal([GameCatalog.ChampionsOfKrynn], GameCatalog.Configured(null));

    [Fact]
    public void SelectionSkipsGamesThatCannotBePlayed()
    {
        var menu = new GameMenu([Unfinished, GameCatalog.ChampionsOfKrynn]);

        Assert.Equal(1, menu.SelectedIndex);
        menu.Move(1);
        Assert.Equal(1, menu.SelectedIndex);
        Assert.False(menu.Select(0));
    }

    [Fact]
    public void NothingIsSelectedWhenNoGameIsPlayable()
    {
        var menu = new GameMenu([Unfinished]);

        menu.Move(1);

        Assert.Null(menu.Selected);
    }
}
