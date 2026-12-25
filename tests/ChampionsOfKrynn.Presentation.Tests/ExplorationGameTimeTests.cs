using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Formats.World;
using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Formats.Maps;
using ChampionsOfKrynn.Presentation.Exploration;
using ModernGoldBox.Core;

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
        character.AddEffect(new ActiveEffect(new(EffectKind.DetectMagic), 3, 1, 0));
        var camp = new CampSession(new Party([character]));
        var world = camp.GetOrCreateKrynnWorld();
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
    public void AMoveThatEndsSlowPoisonShowsCollapsesFromPoison()
    {
        // explore.pas:280 AdvanceTime(1, 1) ages Slow Poison out;
        // EH-11 (user, 2026-12-25): KillCreature prints 'collapses from poison' with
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
        var world = camp.GetOrCreateKrynnWorld();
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
        Assert.Equal("collapses from poison", window.Text);
        Assert.Equal(0.4, session.TimeMessagePauseSeconds, 6);
        Assert.Equal(CreatureStatus.Unconscious, character.Status);

        Assert.Null(session.TimeMessageSound);

        session.AdvanceTimeMessage();

        // fxengine.pas:256-257, cbtmap.pas:529-531: CreatureDowned plays
        // soundIds[1] and pauses with the kill message still shown.
        Assert.True(session.HasTimeMessage);
        Assert.Equal((ushort)5, session.TimeMessageSound);
        Assert.Equal("collapses from poison", session.TimeMessageWindow!.Text);

        session.AdvanceTimeMessage();

        Assert.False(session.HasTimeMessage);
        Assert.Null(session.TimeMessageWindow);
    }

    [Fact]
    public void AnAcidPoolDrainingDuringAMoveShowsTheBottomLine()
    {
        // effhndlr.pas:1787 PrintBottomLine (charhlp.pas:965-971): row 24,
        // no message window.
        var character = new Character(
            new(new(1), "Hero", Race.Human, CharacterClass.Fighter, 0, 0),
            new(),
            new());
        var camp = new CampSession(new Party([character]));
        var instance = camp.NoncombatAcidPools.Add(character.Identity.Id);
        character.AddEffect(new ActiveEffect(
            KnownEffectIds.RemoveAcidPool, 1, instance, 1));
        var world = camp.GetOrCreateKrynnWorld();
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

        Assert.True(session.HasTimeMessage);
        Assert.Equal("The acid drains away..", session.TimeBottomLine);
        Assert.Null(session.TimeMessageWindow);
        Assert.Null(session.TimeMessageSound);
        session.AdvanceTimeMessage();
        Assert.False(session.HasTimeMessage);
        Assert.Null(session.TimeBottomLine);
    }

    private sealed class FixedRandom : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            minimumInclusive;
    }
}
