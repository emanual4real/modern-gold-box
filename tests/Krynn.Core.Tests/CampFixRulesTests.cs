using Krynn.Core.Camp;

namespace Krynn.Core.Tests;

// DKK camp.pas:CampFixMenu (926-1293) and CoK camp.pas:969-1130, with the user's decisions CA-1 to CA-4 and CA-D1 to CA-D9 (compare/camp.md).
public sealed class CampFixRulesTests
{
    private sealed class Member : IFixMember
    {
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
        public void RemoveCurse() { IsCursed = false; Log.Add("curse"); }
        public void CureBlindness() { IsBlind = false; Log.Add("sight"); }
    }

    private sealed class Host : IFixHost
    {
        public List<string> Log { get; } = [];
        public List<int> RestTimes { get; } = [];
        public int RestsInterruptedAfter { get; set; } = int.MaxValue;
        private int rests;
        public int Roll(int count, int sides) => count * sides;
        public void SetRestTime(int minutes) => RestTimes.Add(minutes);
        public Action SaveRestTime() => () => Log.Add("restore");
        private bool Rest() => ++rests > RestsInterruptedAfter;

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

            rules.FinishHealingRest();
            if (Rest())
            {
                return true;
            }

            rules.FinishCureRest();
            return false;
        }
        public void Announce(IFixMember member, string text) => Log.Add(text);
        public void Redraw() => Log.Add("redraw");
    }

    [Fact]
    public void NothingHappensInAnAntiMagicAreaOrWithNothingToFix()
    {
        var member = new Member { MissingHitPoints = 5 };
        var host = new Host();

        Assert.False(host.Run(new CampFixRules([member], host), true));
        Assert.Empty(host.RestTimes);

        member.MissingHitPoints = 0;
        Assert.False(host.Run(new CampFixRules([member], host), false));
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
        var rules = new CampFixRules([first, second], host);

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
        var rules = new CampFixRules([member], host);

        rules.ComputeFixTime();

        Assert.Equal(0, rules.CureLightSlots);
        Assert.Equal([0], host.RestTimes);
    }

    [Fact]
    public void ACureNeedIsCuredEvenAtFullHitPointsAndTheSecondRestIsForTheOtherCures()
    {
        var stoned = new Member { IsStoned = true };
        var caster = new Member();
        caster.SlotCounts[(3, 6)] = 1;
        var host = new Host();
        var rules = new CampFixRules([stoned, caster], host);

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

        Assert.True(host.Run(new CampFixRules([member], host), false));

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

        Assert.False(host.Run(new CampFixRules([blind, second, caster], host), false));

        Assert.Equal(["sight"], blind.Log);
        Assert.Empty(second.Log);
    }
}
