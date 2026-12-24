using Krynn.Core.Characters;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

// CoK's Fix on the shared rules (Krynn.Core CampFixRules), by the user's decisions CA-1 to CA-4 and CA-D1 to CA-D9 (compare/camp.md); DKK camp.pas:926-1293.
public sealed class CampFixPlanTests
{
    [Fact]
    public void ACuredPoisonedMemberIsDetoxifiedAfterTheSecondRest()
    {
        var caster = Create(1, 10, 10);
        caster.SpellSlots.Set(0, 4, 1);
        caster.Abilities[Ability.Wisdom] = new(10, 10);
        var poisoned = Create(2, 10, 10);
        poisoned.AddEffect(new(KnownEffectIds.Poisoned, 0, 1, 0));
        var rest = new RecordingRest();

        var interrupted = new CampFixPlan(new Party([caster, poisoned]), new FixedRandom(8)).Execute(false, rest);

        Assert.False(interrupted);
        Assert.False(poisoned.HasEffect(KnownEffectIds.Poisoned));
        // Cure Serious Wounds' slot is 60 minutes, and the party has nothing missing, so only the cure rest is needed: 60 minutes.
        Assert.Equal([0, 60], rest.Minutes);
    }

    [Fact]
    public void FixDoesNothingInAnAntiMagicAreaOrWhenNothingIsNeeded()
    {
        var hurt = Create(1, 10, 5);
        hurt.Spells.SetMemorized(0, new(SpellKind.CureLightWounds));
        var rest = new RecordingRest();

        Assert.False(new CampFixPlan(new Party([hurt]), new FixedRandom(8)).Execute(true, rest));
        Assert.Empty(rest.Minutes);
        Assert.Equal(5, hurt.CurrentHitPoints);

        Assert.False(new CampFixPlan(new Party([Create(2, 10, 10)]), new FixedRandom(8)).Execute(false, rest));
        Assert.Empty(rest.Minutes);
    }

    [Fact]
    public void AMemorizedCureHealsAndACureNeedAtFullHitPointsStillRuns()
    {
        var healer = Create(1, 10, 10);
        healer.Spells.SetMemorized(0, new(SpellKind.CureBlindness));
        healer.SpellSlots.Set(0, 3, 1);
        healer.Abilities[Ability.Wisdom] = new(10, 10);
        var blind = Create(2, 10, 10);
        blind.AddEffect(new(KnownEffectIds.Blind, 0, 1, 0));
        var plan = new CampFixPlan(new Party([healer, blind]), new FixedRandom(8));

        Assert.False(plan.Execute(false, new RecordingRest()));

        Assert.False(blind.HasEffect(KnownEffectIds.Blind));
        Assert.Contains(plan.Messages, message => message.Who == blind && message.Text == "regains sight");
    }

    [Fact]
    public void AnInterruptedHealingRestEndsFixBeforeAnyCure()
    {
        var hurt = Create(1, 10, 5);
        hurt.Spells.SetMemorized(0, new(SpellKind.CureLightWounds));
        var plan = new CampFixPlan(new Party([hurt]), new FixedRandom(8));

        Assert.True(plan.Execute(false, new RecordingRest { Interrupted = true }));

        Assert.Equal(5, hurt.CurrentHitPoints);
        Assert.Empty(plan.Messages);
    }

    private static Character Create(int id, byte maximumHitPoints, byte currentHitPoints) =>
        new(
            new CharacterIdentity(new(id), $"Character {id}", Race.Human, CharacterClass.Cleric, 0, 0),
            new(),
            new())
        {
            MaximumHitPoints = maximumHitPoints,
            CurrentHitPoints = currentHitPoints,
        };

    private sealed class FixedRandom(int value) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) => Math.Clamp(value, minimumInclusive, maximumInclusive);
    }

    private sealed class RecordingRest : ICampRestService
    {
        public List<int> Minutes { get; } = [];
        public bool Interrupted { get; init; }

        public CampRestOutcome Rest(int minutes)
        {
            Minutes.Add(minutes);
            return new(Interrupted ? 0 : minutes, Interrupted);
        }
    }
}
