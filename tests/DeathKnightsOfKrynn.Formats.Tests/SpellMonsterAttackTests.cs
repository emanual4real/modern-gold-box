using ModernGoldBox.Core.Combat.Spells;
using Krynn.Core.Combat.Spells;
using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;
using Xunit;

namespace DeathKnightsOfKrynn.Formats.Tests;

// Expectations come from magic.pas (DKK): EffStoredFireball 2651, EffGazeCharm 2662, EffBreatheLightning 2680, EffDragonBreath 2710;
// c_effect.pas STORED_FIREBALL 78, GAZE_CHARM 81, BREATH_BOLT 85.
public sealed class SpellMonsterAttackTests
{
    private static (SpellCaster Caster, EffectEngine Engine, RoundCreature Breather, RoundCreature Victim) Setup(byte effect, int roll = 3, int round = 0)
    {
        var breather = ResistanceEffectTests.Creature(1, 5);
        breather.Y = 10;
        var victim = ResistanceEffectTests.Creature(0, 7);
        victim.Y = 10;
        var creatures = new[] { breather, victim };
        var engine = ResistanceEffectTests.Engine(true, roll, creatures);
        engine.Combat.RoundNumber = round;
        engine.State.CurrentCreature = breather;
        EffectEngine.AddEffect(breather, effect, 60, round == 0 ? (byte)0 : (byte)2, false);
        var shapes = new SpellShapes(
            engine.Combat.Arena, (x, y) => (byte)(Array.FindIndex(creatures, c => c.X == x && c.Y == y) + 1), (_, _, _) => []);
        var caster = new SpellCaster(engine, (_, _) => true, _ => false) { Shapes = shapes, InDungeon = true };
        caster.InitSpellFns();
        return (caster, engine, breather, victim);
    }

    private static void Call(EffectEngine engine, RoundCreature creature, byte effect) =>
        engine.CallHandler(effect, creature, creature.Character.Effects.First(e => e.Id == effect), false);

    [Fact]
    public void StoredFireballIsSpentOnceCast()
    {
        var (caster, engine, breather, _) = Setup(78);
        caster.SelectTargets = _ => true;
        Call(engine, breather, 78);
        Assert.DoesNotContain(breather.Character.Effects, e => e.Id == 78);
    }

    [Fact]
    public void StoredFireballStaysWhenNoTargetIsPicked()
    {
        var (caster, engine, breather, _) = Setup(78);
        caster.SelectTargets = _ => false;
        Call(engine, breather, 78);
        Assert.Contains(breather.Character.Effects, e => e.Id == 78);
    }

    [Fact]
    public void GazeCharmRunsCharmPersonOnTheChosenTarget()
    {
        var (caster, engine, breather, _) = Setup(81);
        byte selected = 0;
        var ran = 0;
        caster.SelectTargets = spell => { selected = spell; return true; };
        caster.Register(10, () => ran++);
        Call(engine, breather, 81);
        Assert.Equal(10, selected);
        Assert.Equal(1, ran);
        Assert.Equal(10, engine.State.CurrentSpellIndex);
    }

    [Fact]
    public void GazeCharmDoesNothingWithoutATarget()
    {
        var (caster, engine, breather, _) = Setup(81);
        var ran = 0;
        caster.SelectTargets = _ => false;
        caster.Register(10, () => ran++);
        Call(engine, breather, 81);
        Assert.Equal(0, ran);
    }

    [Fact]
    public void LightningBreathHitsTheTargetAndUsesABreath()
    {
        var (caster, engine, breather, victim) = Setup(85);
        var before = victim.Character.HitPoints.Current;
        caster.SelectTargets = spell =>
        {
            Assert.Equal(51, spell);
            engine.State.TargetX = 7;
            engine.State.TargetY = 10;
            return true;
        };
        Call(engine, breather, 85);
        Assert.True(victim.Character.HitPoints.Current < before || victim.Character.Status != CreatureStatus.Okay);
        Assert.Equal(2, breather.Character.Effects.First(e => e.Id == 85).Strength); // set to 3 at round 0, then one used
        Assert.Equal(0x24, engine.State.ElementMask);
    }

    [Fact]
    public void LightningBreathIsSpentAfterThreeBreaths()
    {
        var (caster, engine, breather, _) = Setup(85, round: 4);
        EffectEngine.ReplaceNode(breather, breather.Character.Effects.First(e => e.Id == 85), new Effect(85, 60, 0, 0));
        var asked = false;
        caster.SelectTargets = _ => asked = true;
        Call(engine, breather, 85);
        Assert.False(asked);
    }

    [Fact]
    public void LightningBreathKeepsItsCountAfterRoundZero()
    {
        var (caster, engine, breather, _) = Setup(85, round: 2);
        caster.SelectTargets = _ => false;
        Call(engine, breather, 85);
        Assert.Equal(2, breather.Character.Effects.First(e => e.Id == 85).Strength);
    }

    [Theory]
    [InlineData(90, 0x30)]
    [InlineData(100, 0x60)]
    [InlineData(104, 0x21)]
    public void DragonBreathSetsItsElementAndHurtsEveryoneInTheCone(byte effect, int element)
    {
        var (caster, engine, breather, victim) = Setup(effect);
        var before = victim.Character.HitPoints.Current;
        caster.SelectTargets = spell =>
        {
            Assert.Equal(36, spell);
            engine.State.TargetX = 7;
            engine.State.TargetY = 10;
            return true;
        };
        Call(engine, breather, effect);
        Assert.Equal(element, engine.State.ElementMask);
        Assert.True(victim.Character.HitPoints.Current < before || victim.Character.Status != CreatureStatus.Okay);
        Assert.Equal(2, breather.Character.Effects.First(e => e.Id == effect).Strength);
    }

    // magic.pas:2694, 2758: "breathes " plus the breath's name (acid, death, fire).
    [Theory]
    [InlineData(90, "breathes acid")]
    [InlineData(100, "breathes death")]
    [InlineData(104, "breathes fire")]
    public void DragonBreathSaysWhatItBreathes(byte effect, string said)
    {
        var (caster, engine, breather, _) = Setup(effect);
        caster.SelectTargets = _ =>
        {
            engine.State.TargetX = 7;
            engine.State.TargetY = 10;
            return true;
        };
        Call(engine, breather, effect);
        Assert.Equal(said, ((CombatCueLog)engine.Messages).Cues.First().Text);
    }

    // magic.pas:2668: the gaze is announced before the charm.
    [Fact]
    public void GazeCharmSaysItGazes()
    {
        var (caster, engine, breather, _) = Setup(81);
        caster.SelectTargets = _ => true;
        caster.Register(10, () => { });
        Call(engine, breather, 81);
        Assert.Equal("gazes!", ((CombatCueLog)engine.Messages).Cues.First().Text);
    }

    [Fact]
    public void DragonBreathHoldsBackWhenAFriendIsInTheWay()
    {
        var (caster, engine, breather, victim) = Setup(104);
        victim.Character = victim.Character.With(_w => { _w.Combat = victim.Character.Combat.With(_w => { _w.Side = 1; }); });
        var before = victim.Character.HitPoints.Current;
        caster.SelectTargets = _ =>
        {
            engine.State.TargetX = 7;
            engine.State.TargetY = 10;
            return true;
        };
        Call(engine, breather, 104);
        Assert.Equal(before, victim.Character.HitPoints.Current);
        Assert.Equal(3, breather.Character.Effects.First(e => e.Id == 104).Strength);
    }

    // magic.pas:2668-2670 (DKK) and cbtmap.pas:SetCreatureFacing (450-452): a monster turning to breathe or cast is scrolled to.
    [Fact]
    public void AMonsterTurningToAttackIsScrolledTo()
    {
        var (caster, engine, breather, _) = Setup(78);
        var log = new CombatCueLog<RoundCreature> { Added = () => { } };
        engine.Messages = log;
        caster.SelectTargets = _ => true;

        Call(engine, breather, 78);

        Assert.Equal((breather.X, breather.Y), log.Cues.Where(cue => cue.Focus is not null).Select(cue => (cue.Focus!.Value.X, cue.Focus.Value.Y)).First());
    }
}
