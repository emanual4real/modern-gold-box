using ModernGoldBox.Core.Magic;
using ModernGoldBox.Core;
using ModernGoldBox.Core.Camp;
using ModernGoldBox.Core.Characters;
using PoolOfRadiance.Core.Characters;

namespace PoolOfRadiance.Core.Tests;

// Expectations come from OVL20.PAS:CheckRestHealing (871), AdvanceAffectDurations and RunRestPeriod.
public sealed class PoolRestTests
{
    private static PoolCharacter Member(byte current, byte maximum) =>
        new() { CurrentHitPoints = current, MaximumHitPoints = maximum };

    [Fact]
    public void ADayOfRestGivesEachHurtMemberAHitPoint()
    {
        var hurt = Member(3, 10);
        var well = Member(8, 8);
        var cursed = Member(1, 8);
        cursed.Effects.Add(new Effect((byte)EffectKind.MummyDiseaseNoHealing, 0, 0, 0));
        var time = new RestTime();
        var clock = new GameClock();
        var resting = new PoolRestingParty([hurt, well, cursed], time, () => clock);
        time.Add(CampRestField.Days);
        var progress = new RestProgress();

        for (var step = 0; step < 287; step++)
        {
            progress.Step(resting, interactive: true);
        }
        Assert.Equal(3, hurt.CurrentHitPoints);
        progress.Step(resting, interactive: true);

        Assert.Equal((4, 8, 1), (hurt.CurrentHitPoints, well.CurrentHitPoints, cursed.CurrentHitPoints));
        Assert.Contains(resting.Notices, notice => notice is RestNotice.PartyHealed { AnyHealed: true });
        Assert.True(time.IsZero);
        Assert.Equal(1, clock[GameClockUnit.Day]);
    }

    // Fix is the Krynn games' (camp.pas:RollMemorizedCures, CureStatusEffects): a cleric who is Okay gives its memorized cures.
    [Fact]
    public void FixSeesBlindnessAndCursesAndCuresThem()
    {
        var member = Member(8, 8);
        var fix = new PoolFixMember(member);
        Assert.Equal((false, false, true), (fix.IsBlind, fix.IsCursed, fix.CanCast));

        member.Effects.Add(new Effect((byte)EffectKind.Blind, 0, 0, 0));
        member.Effects.Add(new Effect((byte)EffectKind.Cursed, 0, 0, 0));
        Assert.Equal((true, true), (fix.IsBlind, fix.IsCursed));
        fix.CureBlindness();
        fix.RemoveCurse();
        Assert.Empty(member.Effects);

        member.Status = CreatureStatus.Unconscious;
        Assert.False(fix.CanCast);
    }

    // OVL20.PAS:636-655: every so many steps a d100 no higher than the chance breaks up the rest.
    [Theory]
    [InlineData(30, true)]
    [InlineData(31, false)]
    public void TheAreaCanBreakUpARest(int roll, bool interrupted)
    {
        var resting = new PoolRestingParty(
            [Member(1, 8)], new RestTime(), () => new GameClock(), () => (2, 30), new Dice(roll));
        var progress = new RestProgress();

        Assert.False(progress.Step(resting, interactive: true));
        Assert.Equal(interrupted, progress.Step(resting, interactive: true));
    }

    private sealed class Dice(int result) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) => result;
    }

    // OVL20.PAS:98: the first effect loses the minutes again when a later one runs out.
    [Fact]
    public void AnEffectRunningOutAgesTheFirstOneAgain()
    {
        var member = Member(1, 1);
        member.Effects.Add(new Effect(1, 60, 0, 0));
        member.Effects.Add(new Effect(2, 5, 0, 0));
        member.Effects.Add(new Effect(3, 60, 0, 0));

        PoolRest.PassMinutes([member], 5);

        Assert.Equal([(1, 50), (3, 55)], member.Effects.Select(effect => ((int)effect.Id, (int)effect.Duration)));
    }

    [Fact]
    public void TimedEffectsAndTheLayOnHandsWaitRunOut()
    {
        var member = Member(1, 1);
        member.LayOnHandsWait = 8;
        member.Effects.Add(new Effect(1, 5, 0, 0));
        member.Effects.Add(new Effect(2, 6, 0, 0));
        member.Effects.Add(new Effect(3, 0, 0, 0));

        PoolRest.PassMinutes([member], 5);

        Assert.Equal(3, member.LayOnHandsWait);
        Assert.Equal([(2, 1), (3, 0)], member.Effects.Select(effect => ((int)effect.Id, (int)effect.Duration)));

        PoolRest.PassMinutes([member], 5);

        Assert.Equal(0, member.LayOnHandsWait);
        Assert.Equal(3, Assert.Single(member.Effects).Id);
    }

    // The user's rule (2026-12-29): a paladin's cure comes back a week after it was used.
    [Fact]
    public void AUsedCureComesBackAfterAWeek()
    {
        var paladin = new PoolOfRadiance.Core.Characters.PoolCharacter { CureWaits = [100, 10080] };

        PoolRest.Age(paladin, 100, _ => { });

        Assert.Equal([(ushort)9980], paladin.CureWaits);
    }
}
