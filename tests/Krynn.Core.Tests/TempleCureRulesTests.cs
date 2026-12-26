using Krynn.Core.Characters;
using Krynn.Core.Temple;
using ModernGoldBox.Core.Characters;

namespace Krynn.Core.Tests;

public sealed class TempleCureRulesTests
{
    private sealed class Patient : ITemplePatient
    {
        public CreatureStatus Status { get; set; }
        public bool InPlay { get; set; }
        public byte HitPoints { get; set; }
        public byte MaximumHitPoints { get; set; } = 30;
        public Race Race { get; set; } = Race.HalfElf;
        public bool IsBlind { get; set; }
        public bool IsPoisoned { get; set; }
        public bool IsCursed { get; set; }
        public void RemovePoisonEffects() => IsPoisoned = false;
    }

    [Fact]
    public void NeutralizingPoisonRevivesWithOneHitPoint()
    {
        // temple.pas:NeutralizePoison (CoK 264-294, DKK 117-137).
        var patient = new Patient { Status = CreatureStatus.Dead, IsPoisoned = true };

        Assert.True(TempleCureRules.NeutralizePoison(patient));
        Assert.False(TempleCureRules.NeutralizePoison(patient));

        Assert.Equal((CreatureStatus.Okay, true, (byte)1), (patient.Status, patient.InPlay, patient.HitPoints));
    }

    [Fact]
    public void StoneToFleshChangesOnlyThePetrified()
    {
        // temple.pas:StoneToFlesh (CoK 330-351, DKK 164-177).
        var patient = new Patient { Status = CreatureStatus.Stoned };

        Assert.True(TempleCureRules.StoneToFlesh(patient));
        Assert.False(TempleCureRules.StoneToFlesh(patient));

        Assert.Equal((byte)1, patient.HitPoints);
    }

    [Fact]
    public void OnlyTheDeadOfOtherRacesAreRaised()
    {
        // temple.pas:RaiseDead: Silvanesti and Qualinesti elves cannot be raised.
        Assert.True(TempleCureRules.CanBeRaised(new Patient { Status = CreatureStatus.Animated }));
        Assert.False(TempleCureRules.CanBeRaised(new Patient { Status = CreatureStatus.Okay }));
        Assert.False(TempleCureRules.CanBeRaised(new Patient { Status = CreatureStatus.Dead, Race = Race.QualinestiElf }));
    }

    [Fact]
    public void HealStopsShortOfTheMaximumByTheRoll()
    {
        // temple.pas:CureWounds, Heal.
        Assert.Equal(17, TempleCureRules.HealAmount(10, 30, (_, _) => 3));
        Assert.Equal(0, TempleCureRules.HealAmount(28, 30, (_, _) => 3));
        Assert.Equal(12, TempleCureRules.WoundCure(3, (dice, sides) => dice * sides / 2 - 3));
    }
}
