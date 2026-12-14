using ChampionsOfKrynn.Core.Combat;
using ModernGoldBox.Engine;
using static ChampionsOfKrynn.Core.Tests.CombatSessionTestCreatures;

namespace ChampionsOfKrynn.Core.Tests;

/// <summary>
/// combat.pas:373 EndOfRound's GameTime.AdvanceTime(1, 1): one minute on
/// the zone clock (gametime.pas:195-211), whose ValidateClock
/// (gametime.pas:164-182) ages every creature on the combat list at a year
/// carry and redraws the clock ornaments when the hours carry into a day
/// (i = 3, line 174).
/// </summary>
public sealed class CombatEndOfRoundClockTests
{
    [Fact]
    public void EachRoundAddsOneMinute()
    {
        var clock = new GameClock(0, 3, 2, 7, 4, 1, 10);
        var session = Start(clock);

        var round = PlayRound(session);

        Assert.Equal(4, clock[GameClockUnit.Minute]);
        Assert.Equal(2, clock[GameClockUnit.TenMinutes]);
        Assert.Equal(new GameClockAdvance(0, 0), round.ClockAdvance);
    }

    [Fact]
    public void NewHourIsNotACarryOutOfTheHours()
    {
        var clock = new GameClock(0, 9, 5, 7, 4, 1, 10);
        var session = Start(clock);

        var round = PlayRound(session);

        Assert.Equal(8, clock[GameClockUnit.Hour]);
        Assert.Equal(0, round.ClockAdvance!.HourCarries);
    }

    [Fact]
    public void NewDayIsReportedAsAnHourCarry()
    {
        var clock = new GameClock(0, 9, 5, 23, 4, 1, 10);
        var session = Start(clock);

        var round = PlayRound(session);

        Assert.Equal(0, clock[GameClockUnit.Hour]);
        Assert.Equal(5, clock[GameClockUnit.Day]);
        Assert.Equal(1, round.ClockAdvance!.HourCarries);
    }

    [Fact]
    public void YearCarryAgesEveryCombatant()
    {
        var clock = new GameClock(0, 9, 5, 23, 29, 11, 255);
        var session = Start(clock);
        foreach (var combatant in session.Combatants)
        {
            combatant.Character.Identity.Age = 20;
        }

        var round = PlayRound(session);

        Assert.Equal(1, round.ClockAdvance!.YearBoundaryCrossings);
        Assert.All(
            session.Combatants,
            combatant => Assert.Equal(21, combatant.Character.Identity.Age));
    }

    [Fact]
    public void NoClockKeepsNoTime()
    {
        var round = PlayRound(Start(null));
        Assert.Null(round.ClockAdvance);
    }

    private static CombatSession Start(GameClock? clock)
    {
        var session = new CombatSession(
            [
                Create(1, CombatSide.Player, new(1, 1)),
                Create(2, CombatSide.Enemy, new(5, 1)),
            ],
            new FixedRandom(1),
            clock: clock);
        session.Start();
        return session;
    }

    private static CombatRoundResult PlayRound(CombatSession session)
    {
        session.BeginRound();
        while (session.AdvanceTurn())
        {
        }
        return session.EndRound();
    }
}
