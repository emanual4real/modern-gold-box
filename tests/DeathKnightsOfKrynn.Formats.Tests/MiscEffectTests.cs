using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;
using DeathKnightsOfKrynn.Formats.Scripting;
using Xunit;

namespace DeathKnightsOfKrynn.Formats.Tests;

// Expectations come from effhndlr.pas (DKK): EffMagicallyHighlighted 805-809, EffEvilStench 1513-1530, EffShockHealsFireSlows 1651-1665
// and EffPaladinCureReset 1748-1754; effect ids from includes/c_effect.pas.
public sealed class MiscEffectTests
{
    private const int Failed = 1;
    private const int Made = 20;

    private static EffectEngine Engine(int roll, params RoundCreature[] creatures)
    {
        var arena = new CombatArena(Enumerable.Repeat((byte)5, CombatArena.Width * CombatArena.Height).ToArray());
        return new FightAiServices(creatures, new CombatState(arena, [], [], [], []) { InCombat = true },
            ResistanceEffectTests.Table(), 0, 0, 0, new CombatRollsTests.Scripted([roll])).Effects;
    }

    [Fact]
    public void HighlightingMakesBothArmorClassesTwoWorse()
    {
        var creature = ResistanceEffectTests.WithEffect(13);
        var front = creature.Character.Combat.FrontArmorClass;
        var rear = creature.Character.Combat.RearArmorClass;
        var engine = Engine(Failed, creature);

        engine.TriggerEffect(creature, 13);

        Assert.Equal(front + 2, creature.Character.Combat.FrontArmorClass);
        Assert.Equal(rear + 2, creature.Character.Combat.RearArmorClass);
    }

    [Theory]
    [InlineData(10)]
    [InlineData(5)]
    [InlineData(4)]
    public void PaladinCureResetRestoresOneCureAndOneMoreForEveryFiveLevels(int level)
    {
        var creature = ResistanceEffectTests.WithEffect(110);
        creature.Character = creature.Character.With(_w => {
            _w.Progression = creature.Character.Progression.With(_w => { _w.ClassLevels = [0, 0, 0, (sbyte)level, 0, 0, 0, 0]; });
            _w.Effects = [new Effect(110, 5, 0, 1)];
         });
        var engine = Engine(Failed, creature);

        engine.RemoveEffect(creature, 110);

        Assert.Equal(level / 5 + 1, creature.Character.Identity.CureAbility);
    }

    [Fact]
    public void EvilStenchPutsThePenaltyOnItsOwnerWhenAnAdjacentEnemyFailsItsSave()
    {
        var stinker = ResistanceEffectTests.WithEffect(79);
        var enemy = ResistanceEffectTests.Creature(0, 14);
        var engine = Engine(Failed, stinker, enemy);

        engine.TriggerEffect(stinker, 79);

        // SOURCE DEFECT kept: effhndlr.pas:1527 adds the penalty to the character, not the target.
        Assert.Single(stinker.Character.Effects, e => e.Id == 118);
        Assert.Empty(enemy.Character.Effects);
    }

    [Fact]
    public void EvilStenchDoesNothingToEnemiesThatSaveOrAreFar()
    {
        var stinker = ResistanceEffectTests.WithEffect(79);
        var near = ResistanceEffectTests.Creature(0, 14);
        var far = ResistanceEffectTests.Creature(0, 20);
        var saved = Engine(Made, stinker, near, far);

        saved.TriggerEffect(stinker, 79);
        Assert.DoesNotContain(stinker.Character.Effects, e => e.Id == 118);

        var failed = Engine(Failed, stinker, far);
        failed.TriggerEffect(stinker, 79);
        Assert.DoesNotContain(stinker.Character.Effects, e => e.Id == 118);
    }

    [Fact]
    public void MagicalElectricityHealsByTheDiceCountOfTheLastDamageRoll()
    {
        var creature = ResistanceEffectTests.WithEffect(101);
        var engine = Engine(Failed, creature);
        engine.State.ElementMask = 0x04 | 0x08;
        engine.State.CurrentDiceCount = 4;
        engine.State.CurrentDamage = 30;

        engine.Trigger(6, creature);

        Assert.Equal(14, creature.Character.HitPoints.Current);
        Assert.Equal(0, engine.State.CurrentDamage);
    }

    [Theory]
    [InlineData(0x01 | 0x08)]
    [InlineData(0x02 | 0x08)]
    public void MagicalFireAndColdSlowTheCreatureForTwoD6Minutes(int mask)
    {
        var creature = ResistanceEffectTests.WithEffect(101);
        var engine = Engine(3, creature);
        engine.State.ElementMask = (byte)mask;
        engine.State.CurrentDamage = 9;

        engine.Trigger(6, creature);

        var slowed = Assert.Single(creature.Character.Effects, e => e.Id == 42);
        Assert.Equal(6, slowed.Duration); // 3 + 3
        Assert.Equal(255, slowed.Strength);
        Assert.Equal(0, engine.State.CurrentDamage);
    }

    [Fact]
    public void ANonMagicalAttackJustDoesNothing()
    {
        var creature = ResistanceEffectTests.WithEffect(101);
        var engine = Engine(3, creature);
        engine.State.ElementMask = 0x01;
        engine.State.CurrentDamage = 9;

        engine.Trigger(6, creature);

        Assert.Equal(0, engine.State.CurrentDamage);
        Assert.DoesNotContain(creature.Character.Effects, e => e.Id == 42);
        Assert.Equal(10, creature.Character.HitPoints.Current);
    }
}
