using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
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
        creature.Character = creature.Character.With(_w => {
            _w.Status = status;
            _w.Enabled = enabled;
            _w.Effects = effects;
            _w.HitPoints = creature.Character.HitPoints.With(_w => { _w.Current = (byte)hitPoints; _w.Maximum = 20; });
         });
        return creature;
    }

    [Theory]
    [InlineData(5, 0x01, "takes 5 points of damagefrom fire")]
    [InlineData(5, 0x02, "takes 5 points of damagefrom cold")]
    [InlineData(5, 0x04, "takes 5 points of damagefrom electricity")]
    [InlineData(5, 0x10, "takes 5 points of damagefrom acid")]
    [InlineData(5, 0x08, "takes 5 points of damagefrom magic")]
    [InlineData(1, 0x01, "takes 1 point of damage from fire")]
    [InlineData(5, 0x05, "takes 5 points of damage")]
    public void TheDamageLineNamesTheElement(byte damage, byte mask, string expected)
    {
        // fxengine.pas:1017-1029; the texts have no space before the element (gdconsts.pas:733-747).
        Assert.Equal(expected, DeathKnightsEffectTables.Tables.Texts.DamageMessage(damage, mask));
    }

    [Fact]
    public void TheDamageIsShownAsAFlashWithItsLine()
    {
        var creature = Target();
        var engine = Engine(true, 1, creature);
        engine.State.ElementMask = 0x01;

        engine.InflictNonWeaponDamage(creature, 4, 0, false);

        var cue = Assert.Single(((CombatCueLog)engine.Messages).Cues);
        Assert.Equal(new CombatCue(creature, "takes 4 points of damagefrom fire", true, false, false), cue);
    }

    [Theory]
    [InlineData(3, "goes down")] // exactly its hit points: unconscious
    [InlineData(7, "goes down, and is dying")] // an overkill of 4: dying
    [InlineData(20, "is killed")] // an overkill past 9: dead
    public void ACreatureThatGoesDownSaysSo(byte damage, string expected)
    {
        // fxengine.pas:1044-1062 with charhlp.pas:InflictDamage 1323-1351.
        var creature = Target(hitPoints: 3);
        var engine = Engine(false, 1, creature);

        engine.InflictNonWeaponDamage(creature, damage, 0, false);

        var cues = ((CombatCueLog)engine.Messages).Cues;
        Assert.Equal(expected, cues.Single(cue => !cue.Flash && cue.Text.Length > 0).Text);
        Assert.True(cues[^1].Pause); // outside a fight the line is followed by PauseOnly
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
    public void ACreatureThatGoesDownInAFightSaysSoOnceAndFalls()
    {
        // fxengine.pas:1052-1060; cbtmap.pas:CreatureDowned 536-592 prints nothing.
        var creature = Target(hitPoints: 3);
        var engine = Engine(true, 1, creature);

        engine.InflictNonWeaponDamage(creature, 20, 0, false);

        var cues = ((CombatCueLog)engine.Messages).Cues;
        Assert.Equal("is killed", Assert.Single(cues, cue => !cue.Flash && cue.Text.Length > 0).Text);
        Assert.True(cues[^1].Down);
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
        creature.Character = creature.Character.With(_w => { _w.HitPoints = creature.Character.HitPoints.With(_w => { _w.Maximum = 250; }); });
        var engine = Engine(false, 1, creature);

        engine.RestoreHitPoints(creature, 100, false);

        Assert.Equal(44, creature.Character.HitPoints.Current);
    }
}
