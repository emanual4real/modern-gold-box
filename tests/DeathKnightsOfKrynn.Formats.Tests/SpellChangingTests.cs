using ModernGoldBox.Core.Combat.Spells;
using Krynn.Core.Combat.Spells;
using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;
using Xunit;

namespace DeathKnightsOfKrynn.Formats.Tests;

// Expectations come from magic.pas (DKK): SpellEnlarge 1401, SpellReduce 1429, SpellFriends 1443, SpellSlowPoison 1579, SpellStrength 1684,
// SpellDispelMagic 1760, SpellGiantStrength 2108, SpellPoison 2203, SpellDispelEvil 2253, SpellFumble 2443, SpellYouth 2517.
public sealed class SpellChangingTests
{
    private static (SpellCaster Caster, EffectEngine Engine, RoundCreature Self, RoundCreature Target) Setup(int roll, byte spell, byte level = 3, byte strength = 10)
    {
        var self = ResistanceEffectTests.Creature(0, 5);
        var target = ResistanceEffectTests.Creature(0, 6);
        target.Character = target.Character.With(_w => { _w.Abilities = [.. target.Character.Abilities.Select((a, i) => i == 0 ? new AbilityScore(strength, strength) : a)]; });
        self.Character = self.Character.With(_w => { _w.Progression = self.Character.Progression.With(_w => { _w.ClassLevels = [(sbyte)level, 0, 0, 0, 0, (sbyte)level, 0, 0]; }); });
        var engine = ResistanceEffectTests.Engine(true, roll, self, target);
        engine.State.CurrentCreature = self;
        engine.State.CurrentSpellIndex = spell;
        engine.State.SpellTargets.Add(target);
        return (new SpellCaster(engine, (_, _) => true, _ => false), engine, self, target);
    }

    [Fact]
    public void EnlargeAtLevelThreeGivesStrengthEighteenAndHalfExceptional()
    {
        var (caster, engine, _, target) = Setup(3, 12);
        caster.SpellEnlarge();
        var effect = Assert.Single(target.Character.Effects, e => e.Id == 12);
        Assert.Equal(52, effect.Strength); // 18/51 is stored as 51 + 1
    }

    [Fact]
    public void EnlargeDoesNothingToSomeoneAlreadyStronger()
    {
        var (caster, _, _, target) = Setup(3, 12, strength: 18);
        target.Character = target.Character.With(_w => { _w.BaseExceptionalStrength = 100; });
        caster.SpellEnlarge();
        Assert.Empty(target.Character.Effects);
    }

    [Fact]
    public void ReduceTakesEnlargeOffATargetThatFailsItsSave()
    {
        var (caster, _, _, target) = Setup(3, 13);
        EffectEngine.AddEffect(target, 12, 60, 50, true);
        caster.SpellReduce();
        Assert.Empty(target.Character.Effects);
    }

    [Fact]
    public void ReduceLeavesATargetThatSaves()
    {
        var (caster, _, _, target) = Setup(20, 13);
        EffectEngine.AddEffect(target, 12, 60, 50, true);
        caster.SpellReduce();
        Assert.Single(target.Character.Effects);
    }

    [Fact]
    public void YouthTakesTwoToFiveYearsButNeverBelowEighteen()
    {
        var (caster, _, self, _) = Setup(3, 96);
        self.Character = self.Character.With(_w => { _w.Identity = self.Character.Identity.With(_w => { _w.Age = 30; }); });
        caster.SpellYouth(); // 1d4 rolls 3, plus 1
        Assert.Equal(26, self.Character.Identity.Age);
        self.Character = self.Character.With(_w => { _w.Identity = self.Character.Identity.With(_w => { _w.Age = 19; }); });
        caster.SpellYouth();
        Assert.Equal(18, self.Character.Identity.Age);
    }

    private static string[] Said(EffectEngine engine) => [.. ((CombatCueLog)engine.Messages).Cues.Select(cue => cue.Text)];

    // magic.pas:1422-1426, 1439, 2524-2526.
    [Fact]
    public void EnlargeReduceAndYouthSayWhatHappened()
    {
        var (caster, engine, _, _) = Setup(3, 12);
        caster.SpellEnlarge();
        Assert.Equal(["is stronger"], Said(engine));

        var (reducer, reduceEngine, _, target) = Setup(3, 13);
        EffectEngine.AddEffect(target, 12, 60, 50, true);
        reducer.SpellReduce();
        Assert.Equal(["has been reduced"], Said(reduceEngine));

        var (youth, youthEngine, self, _) = Setup(3, 96);
        self.Character = self.Character.With(_w => { _w.Identity = self.Character.Identity.With(_w => { _w.Age = 19; }); });
        youth.SpellYouth();
        Assert.Equal(["is now 18 years old"], Said(youthEngine));
    }

    [Fact]
    public void EnlargeOfSomeoneAlreadyStrongerIsUnaffected()
    {
        var (caster, engine, _, target) = Setup(3, 12, strength: 18);
        target.Character = target.Character.With(_w => { _w.BaseExceptionalStrength = 100; });
        caster.SpellEnlarge();
        Assert.Equal(["is unaffected"], Said(engine));
    }

    [Fact]
    public void SlowPoisonMakesAPoisonedTargetOkayAndAddsTheHitEffect()
    {
        var (caster, _, _, target) = Setup(3, 26);
        EffectEngine.AddEffect(target, 55, 60, 0, false);
        target.Character = target.Character.With(_w => { _w.Status = CreatureStatus.Dying; _w.Enabled = false; _w.HitPoints = target.Character.HitPoints.With(_w => { _w.Current = 0; }); });
        caster.SpellSlowPoison();
        Assert.Equal(CreatureStatus.Okay, target.Character.Status);
        Assert.Equal(1, target.Character.HitPoints.Current);
        Assert.Contains(target.Character.Effects, e => e.Id == 15 && e.Duration == 10 && e.Strength == 255);
    }

    [Fact]
    public void SlowPoisonDropsAnAnimatedTarget()
    {
        var (caster, engine, _, target) = Setup(3, 26);
        target.Character = target.Character.With(_w => { _w.Status = CreatureStatus.Animated; });
        caster.SpellSlowPoison();
        Assert.Null(engine.State.SpellTargets[0]);
    }

    [Fact]
    public void GiantStrengthLastsOneD4TensPlusFortyAtStrengthTwentyOne()
    {
        var (caster, _, _, target) = Setup(3, 59);
        caster.SpellGiantStrength();
        var effect = Assert.Single(target.Character.Effects, e => e.Id == 113);
        Assert.Equal(70, effect.Duration); // 3 * 10 + 40
        Assert.Equal(121, effect.Strength);
    }

    [Fact]
    public void FriendsGivesTwoD4AsTheStrength()
    {
        var (caster, _, _, target) = Setup(3, 14);
        caster.SpellFriends();
        // A roll of 3 on each of the 2d4 dice; the spell table's effect id decides which effect is added.
        Assert.All(target.Character.Effects, e => Assert.Equal(6, e.Strength));
    }

    [Fact]
    public void StrengthAddsABonusForAFighterAndStoresItPlusOneHundred()
    {
        var (caster, _, _, target) = Setup(3, 35, strength: 14);
        target.Character = target.Character.With(_w => { _w.Progression = target.Character.Progression.With(_w => { _w.ClassLevels = [0, 0, 3, 0, 0, 0, 0, 0]; }); });
        caster.SpellStrength();
        var effect = Assert.Single(target.Character.Effects, e => e.Id == 38);
        Assert.Equal(103, effect.Strength); // the bonus (1d8 rolled 3) + 100
    }

    [Fact]
    public void StrengthDoesNothingWhenItWouldNotBeAnImprovement()
    {
        var (caster, _, _, target) = Setup(3, 35, strength: 18);
        target.Character = target.Character.With(_w => { _w.Progression = target.Character.Progression.With(_w => { _w.ClassLevels = [0, 0, 0, 0, 0, 1, 0, 0]; }); });
        caster.SpellStrength();
        Assert.Empty(target.Character.Effects);
    }

    [Fact]
    public void FumbleBefuddlesATargetThatFailsAndSlowsOneThatSaves()
    {
        var (caster, _, _, failing) = Setup(3, 86);
        caster.SpellFumble();
        Assert.Contains(failing.Character.Effects, e => e.Id == 27);
        var (caster2, _, _, saving) = Setup(20, 86);
        caster2.SpellFumble();
        Assert.Contains(saving.Character.Effects, e => e.Id == 42);
    }

    [Fact]
    public void DispelEvilGivesTheCasterDispellingEvil()
    {
        var (caster, _, self, _) = Setup(3, 73);
        caster.SpellDispelEvil();
        Assert.Contains(self.Character.Effects, e => e.Id == 4);
    }

    [Fact]
    public void DispelMagicRemovesAnEffectWhenTheD100IsUnderTheBudget()
    {
        var (caster, engine, _, target) = Setup(3, 41, level: 3);
        EffectEngine.AddEffect(target, 10, 60, 2, false); // low nibble 2 is under the caster level
        EffectEngine.AddEffect(target, 11, 60, 255, false); // 255 is never dispelled
        caster.Shapes = new SpellShapes(engine.Combat.Arena, (_, _) => 0, (_, _, _) => []);
        caster.SpellDispelMagic();
        Assert.Equal([11], target.Character.Effects.Select(e => e.Id).ToArray());
    }

    [Fact]
    public void DispelMagicKeepsAnEffectWhenTheD100IsAboveTheBudget()
    {
        var (caster, engine, _, target) = Setup(100, 41, level: 3);
        EffectEngine.AddEffect(target, 10, 60, 2, false);
        caster.Shapes = new SpellShapes(engine.Combat.Arena, (_, _) => 0, (_, _, _) => []);
        caster.SpellDispelMagic();
        Assert.Single(target.Character.Effects);
    }

    [Fact]
    public void RegisteredSpellsRunTheirHandlers()
    {
        var (caster, _, self, _) = Setup(3, 73);
        caster.InitSpellFns();
        Assert.True(caster.CastSpell(73, true, false, () => true, () => false, () => { }, () => false));
        Assert.Contains(self.Character.Effects, e => e.Id == 4);
    }

    // magic.pas:1827 (DKK): a dispelled cloud is scrolled to.
    [Fact]
    public void DispelMagicScrollsToACloud()
    {
        var (caster, engine, _, target) = Setup(3, 41, level: 3);
        var log = new CombatCueLog<RoundCreature> { Added = () => { } };
        engine.Messages = log;
        var arena = engine.Combat.Arena;
        arena.SetTerrain(target.X, target.Y, arena.Policy.SpecialTerrains.StinkingCloud);
        engine.State.TargetX = (byte)target.X;
        engine.State.TargetY = (byte)target.Y;
        caster.Shapes = new SpellShapes(arena, (_, _) => 0, (_, _, _) => []);

        caster.SpellDispelMagic();

        Assert.Contains(log.Cues, cue => cue.Focus is { } focus && focus.X == target.X && focus.Y == target.Y);
    }
}
