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

    [Fact]
    public void AMoveThatEndsSlowPoisonShowsDiesFromPoison()
    {
        // explore.pas:280 AdvanceTime(1, 1) ages Slow Poison out;
        // effhndlr.pas:929 KillCreature prints 'dies from poison' with
        // PrintCreatureMessage (charhlp.pas:973-994), then pauses for game
        // delay x 100 ms (textrend.pas:514-517).
        var character = new Character(
            new(new(1), "Hero", Race.Human, CharacterClass.Fighter, 0, 0),
            new(),
            new());
        character.CurrentHitPoints = 5;
        character.AddEffect(new ActiveEffect(KnownEffectIds.SlowPoison, 1, 1, 1));
        character.AddEffect(new ActiveEffect(KnownEffectIds.Poisoned, 0, 1, 0));
        var camp = new CampSession(new Party([character]));
        var world = camp.GetOrCreateWorldState();
        world.SetGameDelay(4);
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
        Assert.Null(session.TimeMessageWindow);

        session.Execute(ExplorationAction.MoveForward);

        var window = Assert.IsType<ChampionsOfKrynn.Presentation.Temple.TempleMessageWindow>(
            session.TimeMessageWindow);
        Assert.Equal("Hero", window.CreatureName);
        Assert.True(window.CreatureInPlay);
        Assert.Equal("dies from poison", window.Text);
        Assert.Equal(0.4, session.TimeMessagePauseSeconds, 6);
        Assert.Equal(CreatureStatus.Dead, character.Status);

        session.AdvanceTimeMessage();

        Assert.Null(session.TimeMessageWindow);
    }

    private sealed class FixedRandom : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            minimumInclusive;
    }
}
