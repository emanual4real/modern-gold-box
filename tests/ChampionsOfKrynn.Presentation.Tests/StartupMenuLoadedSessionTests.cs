using Krynn.Core.Characters;
using ChampionsOfKrynn.Formats.World;
using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Game;
using ChampionsOfKrynn.Presentation.MainMenu;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Presentation.Tests;

public sealed class StartupMenuLoadedSessionTests
{
    [Fact]
    public void NewGameHallKeepsInitialMoonPhases()
    {
        var session = new StartupMenuSession(
            new FixedRandom());

        Assert.Equal((2, 2, 2), session.TopJunctions);
        Assert.Equal(
            session.TopJunctions,
            session.Camp.GetOrCreateKrynnWorld().TopJunctions);
    }

    [Fact]
    public void LoadsRestoredCampAndBeginsAdventure()
    {
        var loaded = new CampSession(
            new Party([Character()]));
        loaded.RestoreWorldState(new KrynnWorldState());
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
    public void ExposesLoadedMoonPhases()
    {
        var world = new KrynnWorldState();
        for (var day = 0; day < 2; day++)
        {
            world.AdvanceTopJunctions();
        }
        var loaded = new CampSession(
            new Party([Character()]));
        loaded.RestoreWorldState(world);
        var session = new StartupMenuSession(
            new FixedRandom());

        session.LoadSession(loaded);

        Assert.Equal((0, 1, 0), session.TopJunctions);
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
