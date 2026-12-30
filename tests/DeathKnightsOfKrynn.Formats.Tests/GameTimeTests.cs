using ModernGoldBox.Core.Items;
using ModernGoldBox.Core.Camp;
using ModernGoldBox.Core.Characters;
using Krynn.Core.Moons;
using DeathKnightsOfKrynn.Core.Camp;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;
using DeathKnightsOfKrynn.Core.Magic;
using Xunit;

namespace DeathKnightsOfKrynn.Formats.Tests;

// Expectations come from gametime.pas (DKK): ClockDisplay 28, TimeOutEffects 64, ValidateClock 144, ValidateRestTime 166, AdvanceTime 176,
// DecrementRestTime 197, TwoDigitStr 225, CampRestMenu 259, CheckRestingHeal 307, CheckMemorizeDone 334, CheckScribeDone 366,
// AdvanceSpellPrep 407, AdvanceSpellPrepBase 432, CampRest 480.
public sealed class GameTimeTests
{
    // What a rest or a preparation check showed, one line each.
    private sealed class Shown : List<RestNotice>
    {
        public IEnumerable<string> Log => this.Select(notice => notice switch
        {
            RestNotice.SpellPrepared done => $"{(done.Scribed ? "scribed" : "memorized")}:{done.Spell}",
            RestNotice.PartyHealed healed => $"healed:{healed.AnyHealed}",
            RestNotice.Interrupted => "interrupted",
            _ => "time",
        });
    }

    private static (GameTime Time, RoundCreature Member, Shown Host) Setup(int roll = 50)
    {
        var member = ResistanceEffectTests.Creature(0, 5);
        var engine = ResistanceEffectTests.Engine(false, roll, member);
        return (new GameTime(engine, [member]), member, new Shown());
    }

    [Fact]
    public void ClockCarriesAndADayStepsTheMoons()
    {
        var (time, _, _) = Setup();
        ushort[] clock = [10, 10, 6, 24, 0, 0, 0];
        time.ValidateClock(clock);
        // The carries cascade in one pass: 10 rounds, 10 minutes, 6 tens and 24 hours make a day.
        Assert.Equal<ushort>([0, 1, 1, 1, 1, 0, 0], clock);
        time.ValidateClock(clock);
        time.ValidateClock(clock);
        Assert.Equal(1, clock[4]);
        Assert.Equal<byte[]>([1, 1, 1], time.Moons.Counter);
    }

    [Fact]
    public void MoonAtItsLimitStepsItsPhaseAndDrawsTheSymbol()
    {
        var moons = new MoonCalendar([277, 269, 273]);
        moons.Counter[1] = 1;
        var drawn = new List<(int, int)>();
        moons.Step((column, symbol) => drawn.Add((column, symbol)));
        Assert.Equal(1, moons.Phase[1]);
        Assert.Equal(0, moons.Counter[1]);
        Assert.Equal([(19, 1 + 269)], drawn);
        moons.Phase[1] = 3;
        moons.Counter[1] = 1;
        moons.Step();
        Assert.Equal(0, moons.Phase[1]);
    }

    [Fact]
    public void AdvanceTimeAddsUnitsAndAgesEffects()
    {
        var (time, member, _) = Setup();
        member.Character = member.Character.With(_w => { _w.Effects = [new Effect(1, 25, 0, 0), new Effect(2, 0, 0, 0)]; });
        time.AdvanceTime(5, 1);
        Assert.Equal(5, time.Clock[1]);
        Assert.Equal<ushort>(20, member.Character.Effects[0].Duration);
        Assert.Equal<ushort>(0, member.Character.Effects[1].Duration);
    }

    [Fact]
    public void TimeOutRemovesAnEffectWhoseTimeRunsOut()
    {
        var (time, member, _) = Setup();
        member.Character = member.Character.With(_w => { _w.Effects = [new Effect(1, 3, 0, 0), new Effect(2, 12, 0, 0)]; });
        time.TimeOutEffects(5, 1);
        Assert.Single(member.Character.Effects);
        Assert.Equal(2, member.Character.Effects[0].Id);
        Assert.Equal<ushort>(7, member.Character.Effects[0].Duration);
    }

    [Fact]
    public void TimeOutInTensOfMinutesCountsTenRoundsEach()
    {
        var (time, member, _) = Setup();
        member.Character = member.Character.With(_w => { _w.Effects = [new Effect(2, 35, 0, 0)]; });
        time.TimeOutEffects(2, 2);
        Assert.Equal<ushort>(15, member.Character.Effects[0].Duration);
    }

    [Fact]
    public void WhileCampingOnlyMembersWithRunningEffectsAreAged()
    {
        var (time, member, _) = Setup();
        member.Character = member.Character.With(_w => { _w.Effects = [new Effect(2, 35, 0, 0)]; });
        time.Camping = true;
        time.TimeOutEffects(5, 1); // nothing runs yet
        Assert.Equal<ushort>(35, member.Character.Effects[0].Duration);
        time.EffectsRunning[1] = true;
        time.TimeOutEffects(5, 1);
        Assert.Equal<ushort>(30, member.Character.Effects[0].Duration);
        Assert.True(time.EffectsRunning[1]);
    }

    [Fact]
    public void ADayOfRestHealsOnePointAndAnnouncesIt()
    {
        var (time, member, host) = Setup();
        time.HealTicks = 287;
        time.RestTime[1] = 5;
        Assert.False(Rest(time, host));
        Assert.Equal(11, member.Character.HitPoints.Current);
        Assert.Single(host.Log, "healed:True");
        Assert.Equal(0, time.HealTicks);
    }

    private static RoundCreature WithSpells(RoundCreature member, bool pending)
    {
        member.Character = member.Character.With(_w => {
            _w.Spells = new SpellBlock([new MemorizedSpell(3, 1, pending), new MemorizedSpell(5, 2, false)], new byte[114], []);
         });
        return member;
    }

    [Fact]
    public void MemorizingFinishesPendingSpellsAndMeasuresTheNext()
    {
        var (time, member, host) = Setup();
        WithSpells(member, true);
        var measure = true;
        var level = time.CheckMemorizeDone(member, ref measure, host);
        Assert.Equal((byte)SpellTable.Get(1)!.Value.Level, level);
        Assert.Empty(host.Log);
        var finish = false;
        time.CheckMemorizeDone(member, ref finish, host);
        Assert.True(finish);
        Assert.False(member.Character.Spells!.Memorized.First(m => m.Slot == 3).Pending);
        Assert.Equal([$"memorized:{SpellNames.Get(1)}"], host.Log);
    }

    [Fact]
    public void CampRestActiveSuppressesMemorizing()
    {
        var (time, member, host) = Setup();
        WithSpells(member, true);
        time.CampRestActive = true;
        var done = false;
        Assert.Equal(0, time.CheckMemorizeDone(member, ref done, host));
        Assert.False(done);
        Assert.True(member.Character.Spells!.Memorized.First(m => m.Slot == 3).Pending);
    }

    [Fact]
    public void ScribingLearnsAScrollSpell()
    {
        var (time, member, host) = Setup();
        WithSpells(member, false);
        var scroll = new Item("", 39, [101, 0, 0], 0, 0, false, 0, false, 1, 0, 0, 0, 0, 0, [new ScrollSpell(4, true), new ScrollSpell(0, false), new ScrollSpell(0, false)]);
        member.Character = member.Character.With(_w => { _w.Items = [scroll]; });
        var done = false;
        time.CheckScribeDone(member, ref done, host);
        Assert.True(done);
        Assert.Equal(1, member.Character.Spells!.Known[3]);
        Assert.Equal([$"scribed:{SpellNames.Get(4)}"], host.Log);
        Assert.Equal(0, member.Character.Items[0].ScrollSpells![0].Spell);
    }

    [Fact]
    public void CampRestRunsTheRestTimeDown()
    {
        var (time, member, host) = Setup();
        time.RestTime[1] = 15;
        Assert.False(Rest(time, host));
        Assert.All(time.RestTime, v => Assert.Equal<ushort>(0, v));
        Assert.Equal(5, time.Clock[1]);
        Assert.Equal(1, time.Clock[2]); // 15 minutes
    }

    [Fact]
    public void CampRestStopsOnAnInterruption()
    {
        var (time, _, host) = Setup(roll: 10);
        time.RestTime[2] = 1; // ten minutes: two steps
        time.RestPeriod = 1;
        time.InterruptPercent = 10;
        Assert.True(Rest(time, host));
        Assert.Contains("interrupted", host.Log);
        Assert.Equal(5, time.RestTime[1] + 10 * time.RestTime[2]);
    }

    [Fact]
    public void NoInterruptionWhenTheRollIsAboveThePercent()
    {
        var (time, _, host) = Setup(roll: 50);
        time.RestTime[1] = 10;
        time.RestPeriod = 1;
        time.InterruptPercent = 10;
        Assert.False(Rest(time, host));
    }

    // A silent rest to its end, or to an interruption, as Fix rests.
    private static bool Rest(GameTime time, ICollection<RestNotice> notices)
    {
        time.BeginRest();
        while (time.RestRemaining)
        {
            if (time.RestStep(false, notices))
            {
                return true;
            }
        }

        return false;
    }
}
