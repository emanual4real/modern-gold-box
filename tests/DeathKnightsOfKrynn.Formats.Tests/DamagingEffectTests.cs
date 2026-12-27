using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;
using DeathKnightsOfKrynn.Formats.Scripting;
using Xunit;

namespace DeathKnightsOfKrynn.Formats.Tests;

// Expectations come from effhndlr.pas (DKK): EffSlowPoisonHit 811-820, EffConRegeneration 1192-1197, EffFireTouch 1456-1466,
// EffImmolate 1387-1402 and EffZapAttacker 1767-1782; effect ids from includes/c_effect.pas.
public sealed class DamagingEffectTests
{
    private static EffectEngine Engine(bool inCombat, int[] rolls, params RoundCreature[] creatures)
    {
        var arena = new CombatArena(Enumerable.Repeat((byte)5, CombatArena.Width * CombatArena.Height).ToArray());
        return new FightAiServices(creatures, new CombatState(arena, [], [], [], []) { InCombat = inCombat },
            ResistanceEffectTests.Table(), 0, 0, 0, new CombatRollsTests.Scripted(rolls)).Effects;
    }

    private static RoundCreature Creature(sbyte side, int x, int hitPoints = 10, params Effect[] effects)
    {
        var creature = ResistanceEffectTests.Creature(side, x);
        creature.Character = creature.Character.With(_w => {
            _w.Effects = effects;
            _w.HitPoints = creature.Character.HitPoints.With(_w => { _w.Current = (byte)hitPoints; _w.Maximum = 20; });
         });
        return creature;
    }

    // effhndlr.pas:1557-1570 (EffIronGolem): magical fire heals it and says so; electricity slows it and says so.
    [Theory]
    [InlineData(0x09, "is healed")]
    [InlineData(0x04, "is Slowed")]
    public void AnIronGolemSaysWhatFireAndElectricityDoToIt(int mask, string expected)
    {
        var golem = Creature(0, 5, 10, new Effect(87, 0, 0, 0));
        var engine = Engine(true, [1], golem);
        engine.State.ElementMask = (byte)mask;
        engine.State.CurrentDamage = 3;

        engine.TriggerEffect(golem, 87);

        Assert.Equal([expected], ((CombatCueLog)engine.Messages).Cues.Select(cue => cue.Text));
    }

    [Theory]
    [InlineData(10, 9)]
    [InlineData(2, 1)]
    [InlineData(1, 1)] // a creature on its last hit point is spared
    public void ASlowPoisonTickCostsAHitPointAndRenewsItself(int hitPoints, int expected)
    {
        var creature = Creature(1, 10, hitPoints, new Effect(15, 10, 3, 1));
        var engine = Engine(false, [1], creature);
        engine.State.ElementMask = 0x04;

        engine.TriggerEffect(creature, 15);

        Assert.Equal(expected, creature.Character.HitPoints.Current);
        Assert.Equal(hitPoints > 1 ? 0 : 4, engine.State.ElementMask); // the element is cleared only when it deals damage
        var renewed = creature.Character.Effects.Last(e => e.Id == 15);
        Assert.Equal((10, 3, 1), (renewed.Duration, renewed.Strength, renewed.OnRemove));
    }

    [Fact]
    public void ASlowPoisonTickDoesNothingWhileTheLockIsSet()
    {
        var creature = Creature(1, 10, 10, new Effect(15, 10, 3, 1));
        var engine = Engine(false, [1], creature);
        engine.State.EffectLock = 1;

        engine.TriggerEffect(creature, 15);

        Assert.Equal(10, creature.Character.HitPoints.Current);
        Assert.Single(creature.Character.Effects);
    }

    [Theory]
    [InlineData(10, 11)]
    [InlineData(20, 20)]
    public void ConstitutionRegenerationHealsAHitPointAndRenewsItself(int hitPoints, int expected)
    {
        var creature = Creature(1, 10, hitPoints, new Effect(62, 60, 2, 1));
        var engine = Engine(false, [1], creature);

        engine.TriggerEffect(creature, 62);

        Assert.Equal(expected, creature.Character.HitPoints.Current);
        var renewed = creature.Character.Effects.Last(e => e.Id == 62);
        Assert.Equal((60, 2, 1), (renewed.Duration, renewed.Strength, renewed.OnRemove));
    }

    [Fact]
    public void ConstitutionRegenerationDoesNothingWhileTheLockIsSet()
    {
        var creature = Creature(1, 10, 10, new Effect(62, 60, 2, 1));
        var engine = Engine(false, [1], creature);
        engine.State.EffectLock = 1;

        engine.TriggerEffect(creature, 62);

        Assert.Equal(10, creature.Character.HitPoints.Current);
        Assert.Single(creature.Character.Effects);
    }

    [Theory]
    [InlineData(new[] { 3, 3, 1 }, 4)] // 2d6 = 6, the save is failed: all of it
    [InlineData(new[] { 3, 3, 20 }, 7)] // the save is made: half of it
    public void FireTouchBurnsTheTargetForTwoD6AndHalfWhenItSaves(int[] rolls, int hitPoints)
    {
        var striker = Creature(0, 10, 10, new Effect(74, 5, 0, 0));
        var target = Creature(1, 11);
        striker.Target = target;
        var engine = Engine(true, rolls, striker, target);
        engine.State.ElementMask = 0x04;

        engine.Trigger(2, striker);

        Assert.Equal(hitPoints, target.Character.HitPoints.Current);
        Assert.Equal(0, engine.State.ElementMask);
        Assert.Equal(2, engine.State.CurrentDiceCount);
    }

    [Fact]
    public void FireTouchNeedsAFightAndATarget()
    {
        var striker = Creature(0, 10, 10, new Effect(74, 5, 0, 0));
        var target = Creature(1, 11);
        var noTarget = Engine(true, [3], striker, target);
        noTarget.Trigger(2, striker);

        striker.Target = target;
        var outside = Engine(false, [3], striker, target);
        outside.Trigger(2, striker);

        Assert.Equal(10, target.Character.HitPoints.Current);
    }

    [Fact]
    public void AnAdjacentAttackerOfAShockCreatureTakesTwiceItsDamageAsMagicalDamage()
    {
        var shocker = Creature(1, 11, 10, new Effect(112, 5, 0, 0));
        var attacker = Creature(0, 10, 20);
        var engine = Engine(true, [1], shocker, attacker);
        engine.State.CurrentCreature = attacker;
        engine.State.CurrentDamage = 3;
        engine.State.ElementMask = 0x01;

        engine.TriggerEffect(shocker, 112);

        Assert.Equal(14, attacker.Character.HitPoints.Current);
        Assert.Equal(10, shocker.Character.HitPoints.Current);
        Assert.Equal(3, engine.State.CurrentDamage);
        Assert.Equal(0x01, engine.State.ElementMask);
    }

    [Fact]
    public void AnAttackerFromAFarCellIsNotZapped()
    {
        var shocker = Creature(1, 15, 10, new Effect(112, 5, 0, 0));
        var attacker = Creature(0, 10, 20);
        var engine = Engine(true, [1], shocker, attacker);
        engine.State.CurrentCreature = attacker;
        engine.State.CurrentDamage = 3;

        engine.TriggerEffect(shocker, 112);

        Assert.Equal(20, attacker.Character.HitPoints.Current);
    }

    [Fact]
    public void ImmolateBurnsEveryoneNextToTheCreatureForOneD6Fire()
    {
        var burner = Creature(0, 10, 10, new Effect(70, 5, 0, 0));
        var ally = Creature(0, 9);
        var enemy = Creature(1, 11);
        var far = Creature(1, 20);
        var engine = Engine(false, [4], burner, ally, enemy, far);

        engine.TriggerEffect(burner, 70);

        Assert.Equal(6, ally.Character.HitPoints.Current);
        Assert.Equal(6, enemy.Character.HitPoints.Current);
        Assert.Equal(10, far.Character.HitPoints.Current);
        Assert.Equal(10, burner.Character.HitPoints.Current);
        Assert.Equal(1, engine.State.CurrentDiceCount);
    }
}
