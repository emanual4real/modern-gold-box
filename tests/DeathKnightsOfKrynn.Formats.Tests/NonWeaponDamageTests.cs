using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;
using DeathKnightsOfKrynn.Formats.Scripting;
using Xunit;

namespace DeathKnightsOfKrynn.Formats.Tests;

// Expectations come from fxengine.pas (DKK): RollDamageDice 677-681, InflictNonWeaponDamage 1004-1064 and RestoreHitPoints 1086-1111,
// with charhlp.pas:InflictDamage 1323-1351.
public sealed class NonWeaponDamageTests
{
    private static EffectEngine Engine(bool inCombat, int roll, params RoundCreature[] creatures)
    {
        var arena = new CombatArena(Enumerable.Repeat((byte)5, CombatArena.Width * CombatArena.Height).ToArray());
        return new FightAiServices(creatures, new CombatState(arena, [], [], [], []) { InCombat = inCombat },
            ResistanceEffectTests.Table(), 0, 0, 0, new CombatRollsTests.Scripted([roll])).Effects;
    }

    private static RoundCreature Target(int hitPoints = 10, CreatureStatus status = CreatureStatus.Okay, bool enabled = true, params Effect[] effects)
    {
        var creature = ResistanceEffectTests.Creature(1, 12);
        creature.Character = creature.Character with
        {
            Status = status,
            Enabled = enabled,
            Effects = effects,
            HitPoints = creature.Character.HitPoints with { Current = (byte)hitPoints, Maximum = 20 },
        };
        return creature;
    }

    [Fact]
    public void RollDamageDiceRollsTheDiceAndKeepsTheirCount()
    {
        var engine = Engine(true, 3, Target());

        Assert.Equal(6, engine.RollDamageDice(2, 6));
        Assert.Equal(2, engine.State.CurrentDiceCount);
        Assert.Equal(3, engine.RollDamageDice(1, 6));
        Assert.Equal(1, engine.State.CurrentDiceCount);
    }

    [Fact]
    public void TheDamageIsTakenOffTheHitPoints()
    {
        var creature = Target();
        var engine = Engine(false, 1, creature);

        engine.InflictNonWeaponDamage(creature, 4, 0, false);

        Assert.Equal(6, creature.Character.HitPoints.Current);
        Assert.Equal(4, engine.State.CurrentDamage);
    }

    [Theory]
    [InlineData(1, 10)] // a made save with reduction 1 takes none
    [InlineData(2, 6)] // reduction 2 takes half (9 / 2 = 4)
    [InlineData(0, 1)] // any other reduction takes it all
    public void AMadeSaveReducesTheDamage(int reduction, int hitPoints)
    {
        var creature = Target();
        var engine = Engine(false, 1, creature);

        engine.InflictNonWeaponDamage(creature, 9, (byte)reduction, true);

        Assert.Equal(hitPoints, creature.Character.HitPoints.Current);
    }

    [Fact]
    public void TheCreaturesEffectsChangeTheDamageOnConditionSix()
    {
        // Immune to electricity (65) takes none of an electric attack.
        var creature = Target(effects: new Effect(65, 3, 0, 0));
        var engine = Engine(false, 1, creature);
        engine.State.ElementMask = 0x04;

        engine.InflictNonWeaponDamage(creature, 9, 0, false);

        Assert.Equal(10, creature.Character.HitPoints.Current);
    }

    [Fact]
    public void ConditionTwentyRunsOnlyWhenTheCreatureDidNotSave()
    {
        // Fire shield (hot) (50) doubles fire damage when the last save was not made.
        var unsaved = Target(effects: new Effect(50, 3, 0, 0));
        var saved = Target(effects: new Effect(50, 3, 0, 0));
        var engine = Engine(false, 1, unsaved, saved);

        engine.State.ElementMask = 0x01;
        engine.InflictNonWeaponDamage(unsaved, 3, 0, false);
        engine.State.ElementMask = 0x01;
        engine.InflictNonWeaponDamage(saved, 3, 0, true);

        Assert.Equal(4, unsaved.Character.HitPoints.Current);
        Assert.Equal(7, saved.Character.HitPoints.Current);
    }

    [Fact]
    public void ADisabledCreatureTakesNoDamage()
    {
        var creature = Target(enabled: false, status: CreatureStatus.Unconscious);
        var engine = Engine(false, 1, creature);

        engine.InflictNonWeaponDamage(creature, 4, 0, false);

        Assert.Equal(10, creature.Character.HitPoints.Current);
    }

    [Fact]
    public void DamageInAFightBreaksASpellBeingCast()
    {
        var creature = Target();
        creature.CanCast = true;
        creature.SpellCast = 7;
        creature.Initiative = 4;
        var engine = Engine(true, 1, creature);

        engine.InflictNonWeaponDamage(creature, 4, 0, false);

        Assert.False(creature.CanCast);
        Assert.Equal(0, creature.Initiative);
    }

    [Fact]
    public void DamageOutOfAFightLeavesTheCastingStateAlone()
    {
        var creature = Target();
        creature.CanCast = true;
        creature.SpellCast = 7;
        var engine = Engine(false, 1, creature);

        engine.InflictNonWeaponDamage(creature, 4, 0, false);

        Assert.True(creature.CanCast);
    }

    [Fact]
    public void ACreatureThatGoesDownInAFightHasItsHitPointEffectsEnded()
    {
        // Sticks to snakes (3) ends at 0 hit points; 3 hit points less 5 damage leaves the creature dying.
        var creature = Target(hitPoints: 3, effects: [new Effect(3, 5, 5, 0), new Effect(65, 5, 0, 0)]);
        var engine = Engine(true, 1, creature);

        engine.InflictNonWeaponDamage(creature, 5, 0, false);

        Assert.Equal(CreatureStatus.Dying, creature.Character.Status);
        Assert.False(creature.Character.Enabled);
        Assert.Equal(0, creature.Character.HitPoints.Current);
        Assert.DoesNotContain(creature.Character.Effects, e => e.Id == 3);
        Assert.Contains(creature.Character.Effects, e => e.Id == 65);
        Assert.Equal(2, creature.DyingTurns);
    }

    [Fact]
    public void ACreatureThatGoesDownOutOfAFightKeepsItsEffects()
    {
        var creature = Target(hitPoints: 3, effects: new Effect(3, 5, 5, 0));
        var engine = Engine(false, 1, creature);

        engine.InflictNonWeaponDamage(creature, 20, 0, false);

        Assert.Equal(CreatureStatus.Dead, creature.Character.Status);
        Assert.Contains(creature.Character.Effects, e => e.Id == 3);
    }

    [Theory]
    [InlineData(CreatureStatus.Okay, 10, 5, false, true, 15)]
    [InlineData(CreatureStatus.Okay, 18, 5, false, true, 20)] // up to the maximum
    [InlineData(CreatureStatus.Okay, 20, 5, true, false, 20)] // a message is asked for and the creature is not hurt
    [InlineData(CreatureStatus.Okay, 20, 5, false, true, 20)] // no message asked for: always healed
    [InlineData(CreatureStatus.Animated, 10, 5, true, true, 15)]
    [InlineData(CreatureStatus.Dead, 0, 5, false, false, 0)]
    [InlineData(CreatureStatus.Stoned, 10, 5, false, false, 10)]
    [InlineData(CreatureStatus.Gone, 10, 5, false, false, 10)]
    public void RestoreHitPointsHealsTheLivingToTheirMaximum(CreatureStatus status, int hitPoints, int healed, bool showMessage, bool result, int expected)
    {
        var creature = Target(hitPoints, status);
        var engine = Engine(false, 1, creature);

        Assert.Equal(result, engine.RestoreHitPoints(creature, (byte)healed, showMessage));
        Assert.Equal(expected, creature.Character.HitPoints.Current);
    }

    [Theory]
    [InlineData(false, CreatureStatus.Dying, CreatureStatus.Okay, true)] // dying becomes unconscious, then gets up out of a fight
    [InlineData(true, CreatureStatus.Dying, CreatureStatus.Unconscious, false)]
    [InlineData(false, CreatureStatus.Unconscious, CreatureStatus.Okay, true)]
    [InlineData(true, CreatureStatus.Unconscious, CreatureStatus.Unconscious, false)]
    public void HealingTheDownedBringsThemUpOnlyOutOfAFight(bool inCombat, CreatureStatus from, CreatureStatus to, bool enabled)
    {
        var creature = Target(0, from, enabled: false);
        var engine = Engine(inCombat, 1, creature);

        Assert.True(engine.RestoreHitPoints(creature, 4, false));

        Assert.Equal(to, creature.Character.Status);
        Assert.Equal(enabled, creature.Character.Enabled);
        Assert.Equal(4, creature.Character.HitPoints.Current);
    }

    [Fact]
    public void TheHitPointSumWrapsAsAByteBeforeTheCap()
    {
        var creature = Target(200);
        creature.Character = creature.Character with { HitPoints = creature.Character.HitPoints with { Maximum = 250 } };
        var engine = Engine(false, 1, creature);

        engine.RestoreHitPoints(creature, 100, false);

        Assert.Equal(44, creature.Character.HitPoints.Current);
    }
}
