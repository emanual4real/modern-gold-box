using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CampCastCommandTests
{
    [Fact]
    public void CuresTargetAndConsumesOneMemorizedSpell()
    {
        var caster = CreateCharacter(1);
        caster.Spells.SetMemorized(0, new(3));
        caster.Spells.SetMemorized(1, new(3));
        var target = CreateCharacter(2);
        target.CurrentHitPoints = 5;

        var result = new CampCastCommand(new FixedRandom(8)).Execute(caster, target, new(3));

        Assert.True(result.Succeeded);
        Assert.Equal(8, result.HealingRolled);
        Assert.Equal(5, result.HealingApplied);
        Assert.Equal(10, target.CurrentHitPoints);
        Assert.Single(caster.Spells.Memorized, spell => spell is not null);
    }

    [Fact]
    public void DeityFourCureLightRollsTwiceItsDie()
    {
        var caster = CreateCharacter(1);
        caster.Identity.Deity = 4;
        caster.Spells.SetMemorized(0, new(3));
        var target = CreateCharacter(2);

        var result = new CampCastCommand(new FixedRandom(4)).Execute(caster, target, new(3));

        Assert.Equal(8, result.HealingRolled);
    }

    [Fact]
    public void PendingSpellIsNotCastable()
    {
        var caster = CreateCharacter(1);
        caster.Spells.SetMemorized(0, new(3), pending: true);

        var result = new CampCastCommand(new FixedRandom(8))
            .Execute(caster, caster, new(3));

        Assert.False(result.Succeeded);
        Assert.NotNull(caster.Spells.Memorized[0]);
    }

    [Fact]
    public void UnsupportedSpellIsNotConsumed()
    {
        var caster = CreateCharacter(1);
        caster.Spells.SetMemorized(0, new(1));

        var result = new CampCastCommand(new FixedRandom(1))
            .Execute(caster, caster, new(1));

        Assert.False(result.Succeeded);
        Assert.NotNull(caster.Spells.Memorized[0]);
        Assert.Contains("not implemented", result.FailureReason);
    }

    [Fact]
    public void AnimatedCasterCannotCast()
    {
        var caster = CreateCharacter(1);
        caster.Status = CreatureStatus.Animated;
        caster.Spells.SetMemorized(0, new(3));

        var result = new CampCastCommand(new FixedRandom(8))
            .Execute(caster, caster, new(3));

        Assert.False(result.Succeeded);
        Assert.Contains("no condition", result.FailureReason);
    }

    private static Character CreateCharacter(int id) =>
        new(
            new CharacterIdentity(new(id), $"Character {id}", Race.Human, CharacterClass.Cleric, 0, 0),
            new(),
            new())
        {
            MaximumHitPoints = 10,
        };

    private sealed class FixedRandom(int value) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(value, minimumInclusive, maximumInclusive);
    }
}
