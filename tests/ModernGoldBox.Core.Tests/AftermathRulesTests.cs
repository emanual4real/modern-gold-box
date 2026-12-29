using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Combat;

namespace ModernGoldBox.Core.Tests;

public sealed class AftermathRulesTests
{
    private sealed class Member : IHealable
    {
        public CreatureStatus Status { get; set; }
        public bool InPlay { get; set; }
        public byte HitPoints { get; set; }
        public byte MaximumHitPoints => 10;
    }

    [Theory]
    [InlineData(CreatureStatus.Running, 0, false, CreatureStatus.Okay, 0)]
    [InlineData(CreatureStatus.Unconscious, 3, false, CreatureStatus.Okay, 3)]
    [InlineData(CreatureStatus.Unconscious, 0, false, CreatureStatus.Unconscious, 0)]
    [InlineData(CreatureStatus.Unconscious, 0, true, CreatureStatus.Okay, 1)]
    [InlineData(CreatureStatus.Dying, 0, false, CreatureStatus.Unconscious, 0)]
    [InlineData(CreatureStatus.Dying, 0, true, CreatureStatus.Okay, 1)]
    [InlineData(CreatureStatus.Dead, 0, true, CreatureStatus.Dead, 0)]
    public void SurvivorsAreRestored(CreatureStatus before, int hitPoints, bool revive, CreatureStatus after, int left)
    {
        // postcbt.pas:DetermineCombatResults (CoK 213-251).
        var member = new Member { Status = before, HitPoints = (byte)hitPoints };

        AftermathRules.RestoreSurvivor(member, revive);

        Assert.Equal((after, (byte)left), (member.Status, member.HitPoints));
        Assert.Equal(after == CreatureStatus.Okay, member.InPlay);
    }

    [Fact]
    public void AStandingPartyMemberWinsAndEndsAFlight()
    {
        var tally = new AfterCombatTally(duel: false, reviveZone: false, anyoneAlive: true, anyoneRunning: true);
        tally.Count(CreatureStatus.Running, onPartySide: true, npc: 0);
        Assert.Equal((true, false, false), (tally.Fled, tally.Defeated, tally.Won));

        tally.Count(CreatureStatus.Okay, onPartySide: true, npc: 0);
        Assert.Equal((false, false, true), (tally.Fled, tally.Defeated, tally.Won));
    }

    // postcbt.pas (CoK 523-556, DKK 486-518).
    [Fact]
    public void RemovedCreaturesAreCounted()
    {
        Assert.Equal(
            (2, true, true),
            AftermathRules.CountRemoved(
                [(CreatureStatus.Dead, false), (CreatureStatus.Running, true), (CreatureStatus.Unconscious, false)]));
        Assert.Equal((1, false, false), AftermathRules.CountRemoved([(CreatureStatus.Okay, true), (CreatureStatus.Dead, false)]));
        Assert.Equal((0, false, false), AftermathRules.CountRemoved([]));
    }
}
