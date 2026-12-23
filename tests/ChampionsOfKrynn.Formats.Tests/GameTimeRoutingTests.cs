using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Exploration;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Formats.Maps;
using ChampionsOfKrynn.Formats.Scripting;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Formats.Tests;

// Exploration and ECL time go through GameTime.AdvanceTime
// (gametime.pas:195-210), which ages the party's effects as well as
// advancing the clock.
public sealed class GameTimeRoutingTests
{
    [Fact]
    public void MovingForwardAgesEffectsByOneOrTenMinutes()
    {
        // explore.pas:277-280.
        var (session, character) = CreateSession(duration: 20);
        var service = new ExplorationMoveCommandService(
            CreateMapState(),
            session.Clock,
            gameTime: session);

        service.MoveForward(searching: false);
        Assert.Equal(19, Assert.Single(character.Effects).Duration);
        service.MoveForward(searching: true);

        Assert.Equal(9, Assert.Single(character.Effects).Duration);
        Assert.Equal(1, session.Clock[GameClockUnit.Minute]);
        Assert.Equal(1, session.Clock[GameClockUnit.TenMinutes]);
    }

    [Fact]
    public void LookAgesEffectsByTenMinutes()
    {
        // explore.pas:365.
        var (session, character) = CreateSession(duration: 10);
        var service = new ExplorationMoveCommandService(
            CreateMapState(),
            session.Clock,
            gameTime: session);

        service.Look(new EclScript(
            [0x8010, 0x8020, 0x8030, 0x8040, 0x8050],
            new byte[0x100],
            20));

        Assert.Empty(character.Effects);
        Assert.Equal(1, session.Clock[GameClockUnit.TenMinutes]);
    }

    [Fact]
    public void OverlandMoveAgesEffectsByTwelveHours()
    {
        // explore.pas:306 AdvanceTime(12, 3).
        var (session, character) = CreateSession(duration: 800);
        var service = new ExplorationMoveCommandService(
            CreateMapState(),
            session.Clock,
            overland: new OverlandMovementState(5, 5),
            gameTime: session);
        service.EnterOverlandMovementMode();

        service.MoveOverland(ExplorationInput.End);

        Assert.Equal(80, Assert.Single(character.Effects).Duration);
        Assert.Equal(12, session.Clock[GameClockUnit.Hour]);
    }

    [Fact]
    public void EclClockAgesEffectsAndKeepsTheAmountsLowByte()
    {
        // EclClock (eclvm.pas:1590-1599): amount $0105 is stored in a Byte
        // as 5, so CLOCK $0105 hours advances five hours.
        var (session, character) = CreateSession(duration: 400);
        var coordinator = new EclScriptCoordinator(
            new EclVirtualMachine(new ZeroRandom()),
            session.Clock,
            gameTime: session);

        coordinator.ExecuteNext(CreateScript([0x34, 2, 0x05, 0x01, 0, 3]));

        Assert.Equal(5, session.Clock[GameClockUnit.Hour]);
        Assert.Equal(100, Assert.Single(character.Effects).Duration);
    }

    private static (CampSession Session, Character Character) CreateSession(
        ushort duration)
    {
        var character = new Character(
            new(new(1), "Hero", Race.Human, CharacterClass.Fighter, 0, 0),
            new(),
            new());
        character.AddEffect(new ActiveEffect(new(EffectKind.DetectMagic), duration, 1, 0));
        return (new CampSession(new Party([character])), character);
    }

    private static ExplorationMapState CreateMapState() =>
        new(
            new GeoMap(
                new byte[GeoMapCodec.PlaneLength],
                new byte[GeoMapCodec.PlaneLength],
                new byte[GeoMapCodec.PlaneLength],
                new byte[GeoMapCodec.PlaneLength]),
            1,
            1,
            MapFacing.South);

    private static EclSession CreateScript(byte[] instructions)
    {
        const int headerLength = 20;
        var code = new byte[0x30];
        Array.Copy(instructions, 0, code, headerLength, instructions.Length);
        return new EclSession(
            new EclScript(
                [0x8014, 0x8014, 0x8014, 0x8014, 0x8014],
                code,
                headerLength));
    }

    private sealed class ZeroRandom : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            minimumInclusive;
    }
}
