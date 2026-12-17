using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Formats.Maps;
using ChampionsOfKrynn.Presentation.Exploration;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Presentation.Tests;

public sealed class ExplorationGameTimeTests
{
    [Fact]
    public void MovingForwardAgesTheCampSessionsParty()
    {
        // MoveParty3D ends with AdvanceTime(1, 1) (explore.pas:280), which
        // ages the party's effects (gametime.pas:209).
        var character = new Character(
            new(new(1), "Hero", Race.Human, CharacterClass.Fighter, 0, 0),
            new(),
            new());
        character.AddEffect(new ActiveEffect(new(5), 3, 1, 0));
        var camp = new CampSession(new Party([character]));
        var world = camp.GetOrCreateWorldState();
        var session = new ExplorationSession(
            camp.Party,
            camp.Clock,
            new GeoMap(
                new byte[256],
                new byte[256],
                new byte[256],
                new byte[256]),
            5,
            5,
            MapFacing.North,
            new FixedRandom(),
            worldState: world,
            gameTime: camp);

        session.Execute(ExplorationAction.MoveForward);

        Assert.Equal(1, camp.Clock[GameClockUnit.Minute]);
        Assert.Equal(2, Assert.Single(character.Effects).Duration);
    }

    private sealed class FixedRandom : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            minimumInclusive;
    }
}
