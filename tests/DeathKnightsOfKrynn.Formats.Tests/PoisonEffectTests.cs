using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;
using Xunit;

namespace DeathKnightsOfKrynn.Formats.Tests;

// Expectations come from effhndlr.pas (DKK): PoisonTarget 1209-1225, EffPoisonAttack 1227-1230, EffStrongPoisonAttack 1552-1555,
// EffSlowPoisonEnd 864-872, EffRegenerateThree 1543-1550, AddEffectIfNoLock 660-667; effect ids from includes/c_effect.pas.
public sealed class PoisonEffectTests
{
    private const int FailedSave = 1;
    private const int MadeSave = 20;

    private static (RoundCreature Striker, RoundCreature Target, EffectEngine Engine) Pair(
        byte effect, int roll, bool inCombat = true, byte targetImmunity = 0, params Effect[] targetEffects)
    {
        var striker = ResistanceEffectTests.WithEffect(effect);
        var target = ResistanceEffectTests.Creature(1, 12);
        target.Character = target.Character.With(_w => {
            _w.Effects = targetEffects;
            _w.Identity = target.Character.Identity.With(_w => { _w.ImmunityFlags = targetImmunity; });
         });
        striker.Target = target;
        return (striker, target, ResistanceEffectTests.Engine(inCombat, roll, striker, target));
    }

    [Theory]
    [InlineData(64)]
    [InlineData(86)]
    public void APoisonAttackKillsATargetThatFailsItsSave(byte effect)
    {
        var (striker, target, engine) = Pair(effect, FailedSave);

        engine.Trigger(2, striker);

        Assert.Equal(CreatureStatus.Dead, target.Character.Status);
        Assert.Contains(target.Character.Effects, e => e.Id == 55 && e.Strength == 255);
    }

    [Theory]
    [InlineData(64, MadeSave, 0, false)]
    [InlineData(64, FailedSave, 0x08, false)] // immune to poison
    [InlineData(86, MadeSave, 0, false)]
    public void ATargetThatSavesOrIsImmuneLives(byte effect, int roll, byte immunity, bool dies)
    {
        var (striker, target, engine) = Pair(effect, roll, targetImmunity: immunity);

        engine.Trigger(2, striker);

        Assert.Equal(dies, target.Character.Status == CreatureStatus.Dead);
        Assert.DoesNotContain(target.Character.Effects, e => e.Id == 55);
    }

    [Fact]
    public void APoisonAttackOutOfCombatDoesNothing()
    {
        var (striker, target, engine) = Pair(64, FailedSave, inCombat: false);

        engine.Trigger(2, striker);

        Assert.Equal(CreatureStatus.Okay, target.Character.Status);
    }

    [Fact]
    public void ThePoisonSaveEffectAddsItsStrengthToTheSaveAndCancelsTheStrongPenalty()
    {
        // A save of 10 against a roll of 8: made with the strength-2 bonus (8 + 0 + 2 = 10), failed without it.
        var plain = Pair(64, 8);
        var protectedTarget = Pair(64, 8, targetEffects: new Effect(116, 3, 2, 0));

        plain.Engine.Trigger(2, plain.Striker);
        protectedTarget.Engine.Trigger(2, protectedTarget.Striker);

        Assert.Equal(CreatureStatus.Dead, plain.Target.Character.Status);
        Assert.Equal(CreatureStatus.Okay, protectedTarget.Target.Character.Status);
    }

    [Fact]
    public void AStrongPoisonCostsTwoOnTheSave()
    {
        // Roll 10 against a save of 10 is made; the strong poison's -2 makes it fail.
        var weak = Pair(64, 10);
        var strong = Pair(86, 10);

        weak.Engine.Trigger(2, weak.Striker);
        strong.Engine.Trigger(2, strong.Striker);

        Assert.Equal(CreatureStatus.Okay, weak.Target.Character.Status);
        Assert.Equal(CreatureStatus.Dead, strong.Target.Character.Status);
    }

    [Fact]
    public void TheEndOfASlowPoisonCollapsesAPoisonedCreatureAndRemovesTheHitEffect()
    {
        var creature = ResistanceEffectTests.WithEffect(22);
        creature.Character = creature.Character.With(_w => {
            _w.Effects = [new Effect(22, 1, 0, 0), new Effect(55, 0, 255, 0), new Effect(15, 10, 0, 1)];
         });
        var engine = ResistanceEffectTests.Engine(true, 1, creature);

        engine.TriggerEffect(creature, 22);

        Assert.Equal(CreatureStatus.Unconscious, creature.Character.Status);
        Assert.DoesNotContain(creature.Character.Effects, e => e.Id == 15);
        Assert.Equal(0, engine.State.EffectLock);
    }

    [Fact]
    public void TheEndOfASlowPoisonLeavesACreatureThatIsNotPoisonedStanding()
    {
        var creature = ResistanceEffectTests.WithEffect(22);
        var engine = ResistanceEffectTests.Engine(true, 1, creature);

        engine.TriggerEffect(creature, 22);

        Assert.Equal(CreatureStatus.Okay, creature.Character.Status);
    }

    [Theory]
    [InlineData(10, 13)]
    [InlineData(19, 20)] // up to the maximum
    [InlineData(20, 20)]
    public void RegenerateThreeHealsThreeUpToTheMaximum(int hitPoints, int expected)
    {
        var creature = ResistanceEffectTests.WithEffect(84);
        creature.Character = creature.Character.With(_w => {
            _w.HitPoints = creature.Character.HitPoints.With(_w => { _w.Current = (byte)hitPoints; _w.Maximum = 20; });
         });
        var engine = ResistanceEffectTests.Engine(true, 1, creature);

        engine.TriggerEffect(creature, 84);

        Assert.Equal(expected, creature.Character.HitPoints.Current);
    }

    [Fact]
    public void AnEffectIsNotAddedWhileTheLockIsSet()
    {
        var creature = ResistanceEffectTests.Creature(1, 10);
        var engine = ResistanceEffectTests.Engine(true, 1, creature);

        Assert.True(engine.AddEffectIfNoLock(creature, 15, 0, 10));
        Assert.Equal(1, creature.Character.Effects.Single(e => e.Id == 15).OnRemove);

        engine.State.EffectLock = 1;
        Assert.False(engine.AddEffectIfNoLock(creature, 62, 0, 60));
        Assert.DoesNotContain(creature.Character.Effects, e => e.Id == 62);
    }
}
