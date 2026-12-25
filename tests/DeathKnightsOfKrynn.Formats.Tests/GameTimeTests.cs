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
    private sealed class Host : ICampRestHost
    {
        public List<string> Log { get; } = [];

        public bool Pending { get; set; }

        public bool Stop { get; set; }

        public bool Rest { get; set; } = true;

        public bool InputPending => Pending;

        public void ShowRestTime(int highlight) { }

        public bool ConfirmStop() => Stop;

        public bool RestMenu() => Rest;

        public void SpellPrepared(RoundCreature creature, bool scribed, byte spell) => Log.Add($"{(scribed ? "scribed" : "memorized")}:{spell}");

        public void PartyHealed(bool anyHealed) => Log.Add($"healed:{anyHealed}");

        public void Interrupted() => Log.Add("interrupted");
    }

    private static (GameTime Time, RoundCreature Member, Host Host) Setup(int roll = 50)
    {
        var member = ResistanceEffectTests.Creature(0, 5);
        var engine = ResistanceEffectTests.Engine(false, roll, member);
        return (new GameTime(engine, [member]), member, new Host());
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
    public void RestTimeBorrowsFromLargerUnitsAndClearsWhenShort()
    {
        var (time, _, _) = Setup();
        time.RestTime[3] = 1;
        time.DecrementRestTime(5, 1);
        Assert.Equal<ushort>(0, time.RestTime[3]);
        Assert.Equal(55, time.RestTime[2] * 10 + time.RestTime[1]); // an hour less five minutes
        time.RestTime[2] = 0;
        time.RestTime[1] = 2;
        time.DecrementRestTime(5, 1);
        Assert.All(time.RestTime, v => Assert.Equal<ushort>(0, v));
    }

    [Fact]
    public void RestTimeFoldsMonthsIntoDaysAndCapsAtNinetyNine()
    {
        var (time, _, _) = Setup();
        time.RestTime[5] = 2;
        time.ValidateRestTime();
        Assert.Equal<ushort>(60, time.RestTime[4]);
        Assert.Equal<ushort>(0, time.RestTime[5]);
        time.RestTime[5] = 3;
        time.ValidateRestTime();
        Assert.Equal<ushort>(99, time.RestTime[4]);
    }

    [Fact]
    public void TwoDigitsAndTheRestTimeText()
    {
        Assert.Equal("07", GameTime.TwoDigitStr(7));
        Assert.Equal("12", GameTime.TwoDigitStr(123));
        var (time, _, _) = Setup();
        time.RestTime[4] = 1;
        time.RestTime[3] = 2;
        time.RestTime[2] = 3;
        time.RestTime[1] = 4;
        Assert.Equal("01:02:34", time.RestTimeText());
    }

    [Fact]
    public void MenuChoicesPickFieldsAndAddOrSubtract()
    {
        var (time, _, _) = Setup();
        var sel = 2;
        sel = time.ApplyRestMenuChoice(4, sel);
        Assert.Equal<ushort>(5, time.RestTime[1]); // minutes move by five
        sel = time.ApplyRestMenuChoice(1, sel);
        Assert.Equal(4, sel);
        time.ApplyRestMenuChoice(4, sel);
        Assert.Equal<ushort>(1, time.RestTime[4]);
        sel = time.ApplyRestMenuChoice(2, sel);
        time.ApplyRestMenuChoice(4, sel);
        Assert.Equal<ushort>(1, time.RestTime[3]);
        Assert.Equal(4, GameTime.ExtendedKeyChoice(RestMenuKey.Up));
        Assert.Equal(5, GameTime.ExtendedKeyChoice(RestMenuKey.Down));
        Assert.Equal(255, GameTime.ExtendedKeyChoice(RestMenuKey.Left));
        Assert.Equal(6, GameTime.ExtendedKeyChoice(RestMenuKey.Other));
    }

    [Fact]
    public void ADayOfRestHealsOnePointAndAnnouncesIt()
    {
        var (time, member, host) = Setup();
        time.HealTicks = 287;
        time.CheckRestingHeal(false, host);
        Assert.Equal(11, member.Character.HitPoints.Current);
        Assert.Equal(["healed:True"], host.Log);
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
        Assert.Equal(["memorized:1"], host.Log);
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
        Assert.Equal(["scribed:4"], host.Log);
        Assert.Equal(0, member.Character.Items[0].ScrollSpells![0].Spell);
    }

    [Fact]
    public void CampRestRunsTheRestTimeDown()
    {
        var (time, member, host) = Setup();
        time.RestTime[1] = 15;
        Assert.False(time.CampRest(false, host));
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
        Assert.True(time.CampRest(false, host));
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
        Assert.False(time.CampRest(false, host));
    }

    [Fact]
    public void InteractiveRestStopsWhenTheMenuLeavesOrTheKeyIsConfirmed()
    {
        var (time, _, host) = Setup();
        time.RestTime[1] = 15;
        host.Rest = false;
        time.CampRest(true, host);
        Assert.Equal<ushort>(15, time.RestTime[1]);
        host.Rest = true;
        host.Pending = true;
        host.Stop = true;
        time.CampRest(true, host);
        Assert.Equal<ushort>(15, time.RestTime[1]);
    }
}
