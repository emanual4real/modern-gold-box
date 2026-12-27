using Krynn.Core.Time;
using ModernGoldBox.Core.Camp;
using ModernGoldBox.Core.Characters;
using Krynn.Core.Camp;

namespace Krynn.Core.Tests;

// DKK camp.pas:CampFixMenu (926-1293) and CoK camp.pas:969-1130, with the user's decisions CA-1 to CA-4 and CA-D1 to CA-D9 (compare/camp.md).
public sealed class CampFixRulesTests
{
    private sealed class Member : IFixMember
    {
        public IPartyMember Shown => null!;
        public bool CanCast { get; set; } = true;
        public bool WisdomAboveThree { get; set; } = true;
        public int MissingHitPoints { get; set; }
        public Dictionary<(int, int), int> SlotCounts { get; } = [];
        public List<FixCure> Cures { get; } = [];
        public bool IsRaisable { get; set; }
        public bool IsStoned { get; set; }
        public bool IsCursed { get; set; }
        public bool IsPoisoned { get; set; }
        public bool IsFeebleminded { get; set; }
        public bool IsBlind { get; set; }
        public List<string> Log { get; } = [];
        public int Slots(int castClass, int level) => SlotCounts.GetValueOrDefault((castClass, level));
        public IReadOnlyList<FixCure> MemorizedCures => Cures;
        public bool Heal(int amount)
        {
            MissingHitPoints -= amount;
            Log.Add("heal " + amount);
            return true;
        }
        public void CureFeeblemindedness() { IsFeebleminded = false; IsBlind = false; Log.Add("mind"); }
        public void StoneToFlesh() { IsStoned = false; Log.Add("flesh"); }
        public void NeutralizePoison() { IsPoisoned = false; Log.Add("poison"); }
        public void RaiseDead() { IsRaisable = false; Log.Add("raise"); }
        public IReadOnlyList<RestNotice> RemoveCurse() { IsCursed = false; Log.Add("curse"); return []; }
        public void CureBlindness() { IsBlind = false; Log.Add("sight"); }
    }

    // The game around the rules: the rest time, dice that roll their highest, and the rests between the stages.
    private sealed class Host
    {
        public List<string> Log { get; } = [];
        public List<int> RestTimes { get; } = [];
        public int RestsInterruptedAfter { get; set; } = int.MaxValue;
        private int rests;
        public RestTime Time { get; } = new();

        public CampFixRules Rules(params IFixMember[] party) => new(party, Time, (count, sides) => count * sides);

        public int Minutes => int.Parse(Time.HoursText) * 60 + int.Parse(Time.MinutesText);

        private bool Rest()
        {
            RestTimes.Add(Minutes);
            return ++rests > RestsInterruptedAfter;
        }

        // The whole Fix as the games run it, a rest before each stage.
        public bool Run(CampFixRules rules, bool antiMagic)
        {
            if (!rules.Begin(antiMagic))
            {
                return false;
            }

            if (Rest())
            {
                return true;
            }

            Show(rules.FinishHealingRest());
            if (Rest())
            {
                return true;
            }

            Show(rules.FinishCureRest());
            return false;
        }

        private void Show(IReadOnlyList<RestNotice> notices) =>
            Log.AddRange(notices.OfType<RestNotice.Creature>().Select(notice => notice.Text));
    }

    [Fact]
    public void NothingHappensInAnAntiMagicAreaOrWithNothingToFix()
    {
        var member = new Member { MissingHitPoints = 5 };
        var host = new Host();

        Assert.False(host.Run(host.Rules(member), true));
        Assert.Empty(host.RestTimes);

        member.MissingHitPoints = 0;
        Assert.False(host.Run(host.Rules(member), false));
        Assert.Empty(host.RestTimes);
    }

    [Fact]
    public void MemorizedCuresHealInPartyOrderAndTheSlotsAddToThePool()
    {
        var first = new Member { MissingHitPoints = 6 };
        var second = new Member { MissingHitPoints = 40 };
        first.Cures.Add(FixCure.CureLightWounds);
        first.SlotCounts[(0, 1)] = 1;
        var host = new Host();
        var rules = host.Rules(first, second);

        Assert.False(host.Run(rules, false));

        // Cure Light 1d8 = 8 from the memorized spell and 8 from the slot: 16 in all, 6 to the first and 10 to the second.
        Assert.Equal(["heal 6"], first.Log);
        Assert.Equal(["heal 10"], second.Log);
        Assert.Equal(0, rules.HealPool);
    }

    [Fact]
    public void ALowWisdomMemberGivesNoSlots()
    {
        var member = new Member { MissingHitPoints = 20, WisdomAboveThree = false };
        member.SlotCounts[(0, 1)] = 2;
        var host = new Host();
        var rules = host.Rules(member);

        rules.ComputeFixTime();

        Assert.Equal(0, rules.CureLightSlots);
        Assert.Equal(0, host.Minutes);
    }

    [Fact]
    public void ACureNeedIsCuredEvenAtFullHitPointsAndTheSecondRestIsForTheOtherCures()
    {
        var stoned = new Member { IsStoned = true };
        var caster = new Member();
        caster.SlotCounts[(3, 6)] = 1;
        var host = new Host();
        var rules = host.Rules(stoned, caster);

        Assert.False(host.Run(rules, false));

        Assert.Equal(["flesh"], stoned.Log);
        Assert.Contains(CampFixRules.FleshMessage, host.Log);
        Assert.Equal(90, host.RestTimes.Last());
    }

    [Fact]
    public void AnInterruptedFirstRestEndsFixBeforeAnyCure()
    {
        var member = new Member { MissingHitPoints = 4, IsPoisoned = true };
        member.Cures.Add(FixCure.NeutralizePoison);
        var host = new Host { RestsInterruptedAfter = 0 };

        Assert.True(host.Run(host.Rules(member), false));

        Assert.Empty(member.Log);
    }

    [Fact]
    public void ABlindMemberIsCuredAndACureIsUsedUp()
    {
        var blind = new Member { IsBlind = true };
        var second = new Member { IsBlind = true };
        var caster = new Member();
        caster.SlotCounts[(0, 3)] = 1;
        var host = new Host();

        Assert.False(host.Run(host.Rules(blind, second, caster), false));

        Assert.Equal(["sight"], blind.Log);
        Assert.Empty(second.Log);
    }
}
