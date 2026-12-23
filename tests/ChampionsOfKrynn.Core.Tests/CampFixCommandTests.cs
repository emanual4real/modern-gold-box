using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Core.Characters;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CampFixCommandTests
{
    [Fact]
    public void FullyHealsInPartyOrderWithMemorizedAndSlotHealing()
    {
        var first = CreateCharacter(1, 10, 7);
        var second = CreateCharacter(2, 10, 4);
        first.SpellSlots.Set(0, 1, 1);
        first.Spells.SetMemorized(0, new(SpellKind.CureLightWounds));
        var rest = new RecordingRestService();

        var result = new CampFixCommand(new FixedRandom(8), rest).Execute(new Party([first, second]));

        Assert.False(result.Interrupted);
        Assert.Equal(9, result.MissingHitPoints);
        Assert.Equal(16, result.HealingRolled);
        Assert.Equal(9, result.HealingApplied);
        Assert.Equal(10, first.CurrentHitPoints);
        Assert.Equal(10, second.CurrentHitPoints);
        Assert.Equal(85, result.RestMinutes);
    }

    // camp.pas:995-999: only a memorized cure heals. A spent one stays in
    // its slot as pending (user override) and must not count.
    [Fact]
    public void PendingCureSpellDoesNotHeal()
    {
        var member = CreateCharacter(1, 10, 5);
        member.Spells.SetMemorized(0, new(SpellKind.CureLightWounds), pending: true);

        var result = new CampFixCommand(new FixedRandom(8), new RecordingRestService())
            .Execute(new Party([member]));

        Assert.Equal(0, result.HealingRolled);
        Assert.Equal(5, member.CurrentHitPoints);
    }

    [Fact]
    public void InterruptedRestDoesNotApplyHealing()
    {
        var member = CreateCharacter(1, 10, 5);
        member.Spells.SetMemorized(0, new(SpellKind.CureLightWounds));
        var rest = new RecordingRestService { Interrupted = true };

        var result = new CampFixCommand(new FixedRandom(8), rest).Execute(new Party([member]));

        Assert.True(result.Interrupted);
        Assert.Equal(0, result.HealingApplied);
        Assert.Equal(5, member.CurrentHitPoints);
        Assert.Equal(0, result.ElapsedMinutes);
    }

    [Fact]
    public void InterruptedRestReportsElapsedTime()
    {
        var member = CreateCharacter(1, 10, 5);
        member.Spells.SetMemorized(0, new(SpellKind.CureLightWounds));
        var rest = new RecordingRestService
        {
            Interrupted = true,
            ElapsedMinutes = 30,
        };

        var result = new CampFixCommand(new FixedRandom(8), rest).Execute(new Party([member]));

        Assert.Equal(30, result.ElapsedMinutes);
    }

    [Fact]
    public void UnconsciousCharacterDoesNotContributeCureCapacity()
    {
        var member = CreateCharacter(1, 10, 5);
        member.Status = CreatureStatus.Unconscious;
        member.SpellSlots.Set(0, 1, 5);

        var result = new CampFixCommand(new FixedRandom(8), new RecordingRestService())
            .Execute(new Party([member]));

        Assert.Equal(0, result.HealingRolled);
        Assert.Equal(0, result.RestMinutes);
        Assert.Equal(5, member.CurrentHitPoints);
    }

    // DECIDED (user, 2026-12-23, Fix; CA-D8): camp.pas:1046-1077 let a member who cannot cast repeat the previous member's minutes (the estimate would be
    // 34 + 34 = 68 and the 420 rest minutes divided by 68 / 18 = 3, giving 140); the port counts only the caster: 34 / 18 = 1, so 420.
    [Fact]
    public void UnconsciousMemberAddsNothingToTheEstimate()
    {
        var caster = CreateCharacter(1, 10, 1);
        caster.SpellSlots.Set(0, 4, 1);
        var unconscious = CreateCharacter(2, 10, 1);
        unconscious.Status = CreatureStatus.Unconscious;

        var result = new CampFixCommand(new FixedRandom(8), new RecordingRestService())
            .Execute(new Party([caster, unconscious]));

        Assert.Equal(18, result.MissingHitPoints);
        Assert.Equal(420, result.RestMinutes);
    }

    [Fact]
    public void HealthyPartyDoesNotRest()
    {
        var rest = new RecordingRestService();

        var result = new CampFixCommand(new FixedRandom(1), rest).Execute(
            new Party([CreateCharacter(1, 10, 10)]));

        Assert.Equal(0, result.RestMinutes);
        Assert.Null(rest.Minutes);
    }

    private static Character CreateCharacter(int id, byte maximumHitPoints, byte currentHitPoints) =>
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
        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(value, minimumInclusive, maximumInclusive);
    }

    private sealed class RecordingRestService : ICampRestService
    {
        public int? Minutes { get; private set; }
        public bool Interrupted { get; init; }
        public int ElapsedMinutes { get; init; }

        public CampRestOutcome Rest(int minutes)
        {
            Minutes = minutes;
            return new(Interrupted ? ElapsedMinutes : minutes, Interrupted);
        }
    }
}
