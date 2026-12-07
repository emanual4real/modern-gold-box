using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Game;
using ChampionsOfKrynn.Presentation.MainMenu;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Presentation.Tests;

public sealed class StartupMenuLoadedSessionTests
{
    [Fact]
    public void LoadsRestoredCampAndBeginsAdventure()
    {
        var loaded = new CampSession(
            new Party([Character()]));
        loaded.RestoreWorldState(new());
        var session = new StartupMenuSession(
            new FixedRandom());

        session.LoadSession(loaded);
        session.BeginLoadedAdventure();

        Assert.Same(loaded, session.Camp);
        Assert.Same(loaded.Party, session.Party);
        Assert.Equal(
            StartupMenuMode.Adventure,
            session.Mode);
        Assert.Equal(
            GameLoopPhase.Exploration,
            session.GameLoop.Phase);
    }

    [Fact]
    public void RejectsLoadingIntoNonemptyMenu()
    {
        var session = new StartupMenuSession(
            new FixedRandom());
        session.Party.Add(Character());

        Assert.Throws<InvalidOperationException>(
            () => session.LoadSession(
                new CampSession(new Party())));
    }

    private static Character Character() =>
        new(
            new(
                new(1),
                "Restored",
                Race.Human,
                CharacterClass.Fighter,
                0,
                0),
            new(),
            new());

    private sealed class FixedRandom : IRandom
    {
        public int Next(
            int minimumInclusive,
            int maximumInclusive) =>
            minimumInclusive;
    }
}
