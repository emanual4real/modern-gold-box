using Krynn.Core.Characters;
using Krynn.Core.Combat;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Combat;

namespace Krynn.Core.Tests;

public sealed class AfterCombatRulesTests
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

        AfterCombatRules.RestoreSurvivor(member, revive);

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

    [Fact]
    public void TreasureAndClassesSetTheExperience()
    {
        // postcbt.pas:DetermineLootExp and AwardExperience.
        Assert.Equal(2 + 250 + 2200 + 800, AfterCombatRules.TreasureExperience(1, 1, 1, [2, 0, -1]));
        Assert.Equal(110, AfterCombatRules.MemberExperience(CharacterClass.Cleric, _ => 15, 100));
        Assert.Equal(100, AfterCombatRules.MemberExperience(CharacterClass.Fighter, _ => 15, 100));
        Assert.Equal(50, AfterCombatRules.MemberExperience(CharacterClass.FighterMage, _ => 18, 100));
        Assert.Equal(33, AfterCombatRules.MemberExperience(CharacterClass.ClericFighterMage, _ => 18, 100));
    }
}
