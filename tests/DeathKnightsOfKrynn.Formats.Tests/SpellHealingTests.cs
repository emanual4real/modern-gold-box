using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;
using Xunit;

namespace DeathKnightsOfKrynn.Formats.Tests;

// Expectations come from magic.pas (DKK): SpellCureLightWounds 1313, SpellResurrection 1355, SpellRestoration 1459, SpellCureBlindness 1725,
// CuredDisease 1738, SpellHeal 2032, SpellCureSeriousWounds 2096, SpellPotionOfHealing 2138, SpellNeutralizePoison 2180, SpellCureCriticalWounds
// 2227, SpellRaiseDead 2265, SpellHealSelf 2539; InitSpellFns 2826. Every die rolls 3 (the scripted number is the same for each).
public sealed class SpellHealingTests
{
    private static (SpellCaster Caster, DeathKnightsOfKrynn.Core.Combat.EffectEngine Engine, RoundCreature Target) Setup(
        sbyte deity = 0, Func<RoundCreature, RoundCreature>? prepare = null, bool noTarget = false)
    {
        var self = ResistanceEffectTests.Creature(0, 5);
        self.Character = self.Character.With(_w => { _w.Identity = self.Character.Identity.With(_w => { _w.Deity = deity; }); });
        var target = ResistanceEffectTests.Creature(0, 6);
        target.Character = target.Character.With(_w => { _w.HitPoints = new HitPoints(10, 40, 40, 40, 0); });
        target = prepare?.Invoke(target) ?? target;
        var engine = ResistanceEffectTests.Engine(false, 3, self, target);
        engine.State.CurrentCreature = self;
        if (!noTarget)
        {
            engine.State.SpellTargets.Add(target);
        }

        return (new SpellCaster(engine, (_, _) => true, _ => false), engine, target);
    }

    private static RoundCreature With(RoundCreature creature, Func<DeathKnightsCharacter, DeathKnightsCharacter> change)
    {
        creature.Character = change(creature.Character);
        return creature;
    }

    private static bool Has(RoundCreature creature, byte effect) => creature.Character.Effects.Any(e => e.Id == effect);

    [Theory]
    [InlineData(0, 13)]
    [InlineData(4, 16)]
    public void CureLightHealsOneDieAndAnotherForTheHealingDeity(int deity, int expected)
    {
        var (caster, _, target) = Setup((sbyte)deity);
        caster.SpellCureLightWounds();
        Assert.Equal(expected, target.Character.HitPoints.Current);
    }

    [Theory]
    [InlineData(0, 17)]
    [InlineData(4, 20)]
    public void CureSeriousHealsTwoDicePlusOne(int deity, int expected)
    {
        var (caster, _, target) = Setup((sbyte)deity);
        caster.SpellCureSeriousWounds();
        Assert.Equal(expected, target.Character.HitPoints.Current);
    }

    [Theory]
    [InlineData(0, 22)]
    [InlineData(4, 25)]
    public void CureCriticalHealsThreeDicePlusThree(int deity, int expected)
    {
        var (caster, _, target) = Setup((sbyte)deity);
        caster.SpellCureCriticalWounds();
        Assert.Equal(expected, target.Character.HitPoints.Current);
    }

    private static string[] Said(DeathKnightsOfKrynn.Core.Combat.EffectEngine engine) =>
        [.. ((CombatCueLog)engine.Messages).Cues.Select(cue => cue.Text)];

    // magic.pas:1321, 2038-2052: a cure spell announces how well the target is healed; Heal says "is healed" without the status.
    [Fact]
    public void ACureSpellAnnouncesTheHealStatusAndPotionOfHealingSaysHealed()
    {
        var (caster, engine, _) = Setup();
        caster.SpellCureLightWounds();
        Assert.Equal(["is partially healed"], Said(engine));

        var (potion, potionEngine, _) = Setup();
        potion.SpellPotionOfHealing();
        Assert.Equal(["is healed"], Said(potionEngine));
    }

    // magic.pas:2282 and 2196-2200.
    [Fact]
    public void NeutralizePoisonSaysWhatItDid()
    {
        var (caster, engine, _) = Setup();
        caster.SpellNeutralizePoison();
        Assert.Equal(["is unaffected"], Said(engine));
    }

    [Fact]
    public void TheCuresDoNothingWithNoTargets()
    {
        var (caster, _, target) = Setup(noTarget: true);
        caster.SpellCureLightWounds();
        caster.SpellCureSeriousWounds();
        caster.SpellCureCriticalWounds();
        caster.SpellHeal();
        caster.SpellHealSelf();
        Assert.Equal(10, target.Character.HitPoints.Current);
    }

    [Fact]
    public void HealRestoresAllButOneDieAndCuresBlindnessAndFeeblemindedness()
    {
        var (caster, _, target) = Setup(prepare: t => With(t, c => c.With(_w => { _w.Effects = [new Effect(33, 5, 0, 0), new Effect(61, 5, 0, 0)]; })));

        caster.SpellHeal();

        Assert.Equal(37, target.Character.HitPoints.Current); // 40 - 10 - 3 lost, restored
        Assert.False(Has(target, 33));
        Assert.False(Has(target, 61));
    }

    [Fact]
    public void HealLeavesATargetWithinTheDieOfFullAlone()
    {
        var (caster, _, target) = Setup(prepare: t => With(t, c => c.With(_w => { _w.HitPoints = new HitPoints(38, 40, 40, 40, 0); })));
        caster.SpellHeal();
        Assert.Equal(38, target.Character.HitPoints.Current);
    }

    [Fact]
    public void PotionOfHealingAndHealSelfGiveTwoDicePlusTwo()
    {
        var (caster, _, target) = Setup();
        caster.SpellPotionOfHealing();
        Assert.Equal(18, target.Character.HitPoints.Current);
        caster.SpellHealSelf();
        Assert.Equal(26, target.Character.HitPoints.Current);
    }

    [Fact]
    public void CureBlindnessEndsBlindness()
    {
        var (caster, _, target) = Setup(prepare: t => With(t, c => c.With(_w => { _w.Effects = [new Effect(33, 5, 0, 0)]; })));
        caster.SpellCureBlindness();
        Assert.Empty(target.Character.Effects);
    }

    [Fact]
    public void ThereIsNoDiseaseToCure()
    {
        Assert.Equal(0, SpellCaster.CuredDisease());
        SpellCaster.SpellCureDisease();
    }

    private static DeathKnightsCharacter Dead(DeathKnightsCharacter c, Race race = Race.Human, byte con = 12, CreatureStatus status = CreatureStatus.Dead)
    {
        var abilities = c.Abilities.ToArray();
        abilities[4] = new AbilityScore(con, con);
        return c.With(_w => {
            _w.Status = status;
            _w.Enabled = false;
            _w.Abilities = abilities;
            _w.HitPoints = new HitPoints(0, 30, 30, 30, 0);
            _w.Identity = c.Identity.With(_w => { _w.Race = race; });
            _w.Effects = [new Effect(55, 5, 0, 0)];
         });
    }

    [Fact]
    public void ResurrectionRaisesADeadNonElfAtFullHitPointsAndCuresPoison()
    {
        var (caster, _, target) = Setup(prepare: t => With(t, c => Dead(c)));

        caster.SpellResurrection();

        Assert.Equal(CreatureStatus.Okay, target.Character.Status);
        Assert.True(target.Character.Enabled);
        Assert.Equal(30, target.Character.HitPoints.Current);
        Assert.False(Has(target, 55));
    }

    [Theory]
    [InlineData(Race.SilvanestiElf, 12, CreatureStatus.Dead)]
    [InlineData(Race.QualinestiElf, 12, CreatureStatus.Dead)]
    [InlineData(Race.Human, 0, CreatureStatus.Dead)]
    [InlineData(Race.Human, 12, CreatureStatus.Unconscious)]
    [InlineData(Race.Human, 12, CreatureStatus.Animated)]
    public void ResurrectionNeedsADeadNonElfWithConstitution(Race race, int con, CreatureStatus status)
    {
        var (caster, _, target) = Setup(prepare: t => With(t, c => Dead(c, race, (byte)con, status)));

        caster.SpellResurrection();

        Assert.Equal(status, target.Character.Status);
        Assert.Equal(0, target.Character.HitPoints.Current);
    }

    [Theory]
    [InlineData(CreatureStatus.Dead)]
    [InlineData(CreatureStatus.Animated)]
    public void RaiseDeadWakesTheDeadOrAnimatedAtOneHitPointForAPointOfConstitution(CreatureStatus status)
    {
        var (caster, engine, target) = Setup(prepare: t => With(t, c => Dead(c, status: status)));

        caster.SpellRaiseDead();

        Assert.Equal(CreatureStatus.Okay, target.Character.Status);
        Assert.True(target.Character.Enabled);
        Assert.Equal(1, target.Character.HitPoints.Current);
        Assert.Equal(11, target.Character.Abilities[4].Base);
        Assert.False(Has(target, 55));
        Assert.Equal(0, engine.State.EffectLock);
    }

    [Theory]
    [InlineData(Race.SilvanestiElf, 12, CreatureStatus.Dead)]
    [InlineData(Race.QualinestiElf, 12, CreatureStatus.Animated)]
    [InlineData(Race.Human, 0, CreatureStatus.Dead)]
    [InlineData(Race.Human, 12, CreatureStatus.Unconscious)]
    public void RaiseDeadNeedsAnEarthlyBodyWithConstitutionLeft(Race race, int con, CreatureStatus status)
    {
        var (caster, _, target) = Setup(prepare: t => With(t, c => Dead(c, race, (byte)con, status)));

        caster.SpellRaiseDead();

        Assert.Equal(status, target.Character.Status);
    }

    [Fact]
    public void NeutralizePoisonRemovesPoisonAndPutsTheTargetOnItsFeet()
    {
        var (caster, _, target) = Setup(prepare: t => With(t, c => c.With(_w => {
            _w.Status = CreatureStatus.Unconscious;
            _w.Enabled = false;
            _w.HitPoints = new HitPoints(0, 30, 30, 30, 0);
            _w.Effects = [new Effect(55, 5, 0, 0), new Effect(22, 5, 0, 0), new Effect(15, 5, 0, 0)];
         })));

        caster.SpellNeutralizePoison();

        Assert.Empty(target.Character.Effects);
        Assert.Equal(CreatureStatus.Okay, target.Character.Status);
        Assert.True(target.Character.Enabled);
        Assert.Equal(1, target.Character.HitPoints.Current);
    }

    [Fact]
    public void NeutralizePoisonDropsAnAnimatedTargetAndLeavesTheUnpoisonedAlone()
    {
        var (caster, engine, animated) = Setup(prepare: t => With(t, c => c.With(_w => { _w.Status = CreatureStatus.Animated; _w.Effects = [new Effect(55, 5, 0, 0)]; })));
        caster.SpellNeutralizePoison();
        Assert.Null(engine.State.SpellTargets[0]);
        Assert.True(Has(animated, 55));

        var (caster2, _, healthy) = Setup(prepare: t => With(t, c => c.With(_w => { _w.Status = CreatureStatus.Unconscious; })));
        caster2.SpellNeutralizePoison();
        Assert.Equal(CreatureStatus.Unconscious, healthy.Character.Status);
    }

    private static DeathKnightsCharacter Drained(DeathKnightsCharacter c, sbyte[] levels, sbyte[] oldLevels, int experience, int oldExperience) =>
        c.With(_w => {
            _w.Progression = c.Progression.With(_w => { _w.ClassLevels = levels; _w.OldClassLevels = oldLevels; _w.Experience = experience; _w.OldExperience = oldExperience; });
            _w.HitPoints = new HitPoints(20, 30, 30, 40, 0);
         });

    [Fact]
    public void RestorationGivesBackTheLostLevelAndTheSharedHitPoints()
    {
        var (caster, _, target) = Setup(prepare: t => With(t, c => Drained(c, [0, 0, 3, 0, 0, 0, 0, 0], [0, 0, 4, 0, 0, 0, 0, 0], 5000, 15000)));
        var before = target.Character.Clone();

        caster.SpellRestoration();

        var after = target.Character;
        Assert.Equal(4, after.Progression.ClassLevels[2]);
        Assert.Equal(30, after.HitPoints.Current); // +10: (40 - 30) / 1 lost level
        Assert.Equal(40, after.HitPoints.Maximum);
        Assert.Equal(15000, after.Progression.Experience); // the only lost level: experience returns to the old total
        var reduction = (byte)(ClassCalculator.ClassConAdj(before, 2) / 1);
        Assert.Equal((byte)(30 + 10 - reduction), after.HitPoints.BaseMaximum);
    }

    [Fact]
    public void RestorationRestoresTheLevelThatNeedsTheLeastExperienceFirst()
    {
        var (caster, _, target) = Setup(prepare: t => With(t, c => Drained(c, [0, 0, 3, 0, 0, 1, 0, 0], [0, 0, 4, 0, 0, 2, 0, 0], 100, 99999)));
        var character = target.Character.Clone();
        long Needed(int index) =>
            ClassTables.ClassProgression[ClassCalculator.ClassSuborderIndex(character, (byte)index)].Experience[character.Progression.ClassLevels[index] - 1];
        var best = Needed(2) <= Needed(5) ? 2 : 5;

        caster.SpellRestoration();

        var after = target.Character.Progression;
        Assert.Equal(character.Progression.ClassLevels[best] + 1, after.ClassLevels[best]);
        Assert.Equal(Needed(best), after.Experience); // two lost levels: experience is that level's
        Assert.Equal(character.Progression.ClassLevels[best == 2 ? 5 : 2], after.ClassLevels[best == 2 ? 5 : 2]);
    }

    [Fact]
    public void RestorationWithNothingLostChangesNothingButTheLevelUpFlag()
    {
        var (caster, _, target) = Setup(prepare: t => With(t, c => Drained(c, [0, 0, 4, 0, 0, 0, 0, 0], [0, 0, 4, 0, 0, 0, 0, 0], 5000, 5000)));
        var before = target.Character.Clone();

        caster.SpellRestoration();

        Assert.Equal(before.Progression.ClassLevels, target.Character.Progression.ClassLevels);
        AssertValue.Equal(before.HitPoints, target.Character.HitPoints);
    }

    [Fact]
    public void InitSpellFnsInstallsTheHealingHandlers()
    {
        var (caster, _, target) = Setup();
        caster.InitSpellFns();

        var cast = caster.CastSpell(3, true, false, () => true, () => false, () => { }, () => false);

        Assert.True(cast);
        Assert.Equal(13, target.Character.HitPoints.Current); // spell 3 is Cure Light Wounds
    }
}
