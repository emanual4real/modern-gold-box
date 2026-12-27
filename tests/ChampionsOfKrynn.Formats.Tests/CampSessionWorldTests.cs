using ModernGoldBox.Core.Camp;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Formats.World;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Formats.Tests;

/// <summary>
/// The camp's clock and top-border ornaments over the real world zones.
/// Moved from the Core tests, which no longer reference the zone storage.
/// </summary>
public sealed class CampSessionWorldTests
{
    [Fact]
    public void KeepsZoneClockWordsCurrentWhileTimePasses()
    {
        // The source clock is the zone 0 words at $18C-$198; AdvanceTime
        // writes every component back to them (gametime.pas:201-208).
        var session = new CampSession(new Party([CreateCharacter()]));
        session.RestoreModernState(
            [0, 8, 5, 23, 4, 2, 1],
            0,
            0);
        var world = session.GetOrCreateKrynnWorld();

        Assert.Equal(
            [0, 0, 8, 0, 5, 0, 23, 0, 4, 0, 2, 0, 1, 0],
            world.Zone0.Slice(0x18C, 14).ToArray());

        session.AdvanceTime(2, GameClockUnit.Minute);

        Assert.Equal(
            [0, 0, 0, 0, 0, 0, 0, 0, 5, 0, 2, 0, 1, 0],
            world.Zone0.Slice(0x18C, 14).ToArray());
    }

    [Fact]
    public void ReadsClockWordsWrittenToTheWorldState()
    {
        var session = new CampSession(new Party([CreateCharacter()]));
        var world = session.GetOrCreateKrynnWorld();

        world.Zone0Storage.Span[0x192] = 6;

        Assert.Equal(6, session.Clock[GameClockUnit.Hour]);
    }

    [Fact]
    public void DayRolloverStepsTheTopBorderOrnaments()
    {
        // gametime.pas:170-176: the clock's hour carry calls
        // ClockDisplay; gametime.pas:46-75 steps the second ornament's
        // phase on every second call.
        var session = new CampSession(new Party([CreateCharacter()]));
        var world = session.GetOrCreateKrynnWorld();

        session.RestFor(1_440);
        Assert.Equal(2, world.TopJunction(1));
        session.RestFor(1_440);

        Assert.Equal(3, world.TopJunction(1));
        Assert.Equal(2, world.TopJunction(0));
        Assert.Equal(2, world.TopJunction(2));
    }

    [Fact]
    public void RestTimeHourCarryAlsoStepsTheOrnaments()
    {
        // SOURCE DEFECT: gametime.pas:185-187 validates the rest time
        // with the game clock's routine, so its hour carry calls
        // ClockDisplay (gametime.pas:176) although no time has passed.
        var session = new CampSession(new Party([CreateCharacter()]));
        var world = session.GetOrCreateKrynnWorld();

        for (var hour = 0; hour < 48; hour++)
        {
            session.RestTime.Add(CampRestField.Hours);
        }

        Assert.Equal(2, session.RestTime.Days);
        Assert.Equal(3, world.TopJunction(1));
        Assert.Equal(0, session.Clock[GameClockUnit.Day]);
    }

    [Fact]
    public void GameTimeDayCarriesStepTheOrnaments()
    {
        // ValidateClock calls ClockDisplay on each day carry
        // (gametime.pas:174), whatever advanced the clock.
        var session = new CampSession(new Party([CreateCharacter()]));
        var world = session.GetOrCreateKrynnWorld();

        session.AdvanceTime(24, GameClockUnit.Hour);
        Assert.Equal(2, world.TopJunction(1));
        session.AdvanceTime(24, GameClockUnit.Hour);

        Assert.Equal(3, world.TopJunction(1));
        Assert.Equal(2, session.Clock[GameClockUnit.Day]);
    }

    private static Character CreateCharacter() =>
        new(
            new CharacterIdentity(new(1), "Test character", Race.Human, CharacterClass.Fighter, 0, 0),
            new(),
            new());
}
