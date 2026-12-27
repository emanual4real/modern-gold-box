using Krynn.Core.Time;
using ModernGoldBox.Core.Camp;
using Krynn.Core.Characters;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

// CoK's Fix on the shared rules (Krynn.Core CampFixRules), by the user's decisions CA-1 to CA-4 and CA-D1 to CA-D9 (compare/camp.md); DKK camp.pas:926-1293.
public sealed class CampFixMemberTests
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

        var interrupted = Execute(new Party([caster, poisoned]), false, rest);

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

        Assert.False(Execute(new Party([hurt]), true, rest));
        Assert.Empty(rest.Minutes);
        Assert.Equal(5, hurt.CurrentHitPoints);

        Assert.False(Execute(new Party([Create(2, 10, 10)]), false, rest));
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
        var rest = new RecordingRest();

        Assert.False(Execute(new Party([healer, blind]), false, rest));

        Assert.False(blind.HasEffect(KnownEffectIds.Blind));
        Assert.Contains(new RestNotice.Creature(new PartyMemberView(blind), "regains sight", false), rest.Shown);
    }

    [Fact]
    public void AnInterruptedHealingRestEndsFixBeforeAnyCure()
    {
        var hurt = Create(1, 10, 5);
        hurt.Spells.SetMemorized(0, new(SpellKind.CureLightWounds));
        var rest = new RecordingRest { Interrupted = true };

        Assert.True(Execute(new Party([hurt]), false, rest));

        Assert.Equal(5, hurt.CurrentHitPoints);
        Assert.Empty(rest.Shown);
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

    // The whole Fix as the camp screen runs it: a rest before each stage.
    private static bool Execute(Party party, bool antiMagic, RecordingRest rest)
    {
        var time = new RestTime();
        var fix = CampFixMember.CreateRules(party, time, new FixedRandom(8));
        if (!fix.Begin(antiMagic))
        {
            return false;
        }

        if (rest.Rest(time))
        {
            return true;
        }

        rest.Shown.AddRange(fix.FinishHealingRest());
        if (rest.Rest(time))
        {
            return true;
        }

        rest.Shown.AddRange(fix.FinishCureRest());
        return false;
    }

    private sealed class RecordingRest
    {
        public List<int> Minutes { get; } = [];

        public List<RestNotice> Shown { get; } = [];

        public bool Interrupted { get; init; }

        public bool Rest(RestTime time)
        {
            Minutes.Add((60 * time.Hours) + time.Minutes);
            return Interrupted;
        }
    }
}
