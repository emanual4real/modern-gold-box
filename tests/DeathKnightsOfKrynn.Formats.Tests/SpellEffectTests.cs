using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;
using DeathKnightsOfKrynn.Formats.Scripting;
using Xunit;

namespace DeathKnightsOfKrynn.Formats.Tests;

// Expectations come from effhndlr.pas (DKK): EffSticksToSnakes 711-724, EffDispelEvil 726-730, EffDispelEvilTouch 984-998,
// EffMindBlank 1171-1178, EffIronSkin 1186-1190, EffIronGolem 1557-1570 and EffDisruption 1807-1817; effect ids from includes/c_effect.pas.
public sealed class SpellEffectTests
{
    private const int Failed = 1;
    private const int Made = 20;

    private static EffectEngine Engine(int roll, params RoundCreature[] creatures)
    {
        var arena = new CombatArena(Enumerable.Repeat((byte)5, CombatArena.Width * CombatArena.Height).ToArray());
        return new FightAiServices(creatures, new CombatState(arena, [], [], [], []) { InCombat = true },
            ResistanceEffectTests.Table(), 0, 0, 0, new CombatRollsTests.Scripted([roll])).Effects;
    }

    private static RoundCreature Kind(RoundCreature creature, byte typeFlags, sbyte levelUndead = 0)
    {
        creature.Character = creature.Character.With(_w => {
            _w.Identity = creature.Character.Identity.With(_w => { _w.TypeFlags = typeFlags; });
            _w.Combat = creature.Character.Combat.With(_w => { _w.LevelUndead = levelUndead; });
         });
        return creature;
    }

    [Fact]
    public void IronSkinImprovesBothArmorClassesByFour()
    {
        var creature = ResistanceEffectTests.WithEffect(60);
        var front = creature.Character.Combat.FrontArmorClass;
        var rear = creature.Character.Combat.RearArmorClass;
        var engine = Engine(Failed, creature);

        engine.Trigger(11, creature);

        Assert.Equal(front - 4, creature.Character.Combat.FrontArmorClass);
        Assert.Equal(rear - 4, creature.Character.Combat.RearArmorClass);
    }

    [Theory]
    [InlineData(0x01 | 0x08, 6, 0, 16)] // magical fire heals
    [InlineData(0x01 | 0x08, 30, 0, 20)] // to the maximum
    [InlineData(0x01, 6, 0, 10)] // plain fire does not heal, and does no damage
    [InlineData(0x02, 6, 0, 10)] // every other element does no damage either
    public void AnIronGolemIsHealedByMagicalFireAndTakesNoDamage(int mask, int damage, int expectedDamage, int hitPoints)
    {
        var creature = ResistanceEffectTests.WithEffect(87);
        var engine = Engine(Failed, creature);
        engine.State.ElementMask = (byte)mask;
        engine.State.CurrentDamage = (byte)damage;
        engine.State.CurrentEffectId = 5;

        engine.Trigger(6, creature);

        Assert.Equal(expectedDamage, engine.State.CurrentDamage);
        Assert.Equal(0, engine.State.CurrentEffectId);
        Assert.Equal(hitPoints, creature.Character.HitPoints.Current);
        Assert.DoesNotContain(creature.Character.Effects, e => e.Id == 42);
    }

    [Fact]
    public void ElectricitySlowsAnIronGolemForThreeMinutes()
    {
        var creature = ResistanceEffectTests.WithEffect(87);
        var engine = Engine(Failed, creature);
        engine.State.ElementMask = 0x04;
        engine.State.CurrentDamage = 9;

        engine.Trigger(6, creature);

        Assert.Equal(0, engine.State.CurrentDamage);
        var slowed = Assert.Single(creature.Character.Effects, e => e.Id == 42);
        Assert.Equal(3, slowed.Duration);
        Assert.Equal(255, slowed.Strength);
    }

    [Theory]
    [InlineData(0x01, -7)]
    [InlineData(0x00, 0)]
    public void DispellingEvilCostsAnEvilAttackerSevenOnTheRoll(int attackerFlags, int change)
    {
        var defender = ResistanceEffectTests.WithEffect(4);
        var attacker = Kind(ResistanceEffectTests.Creature(1, 12), (byte)attackerFlags);
        var engine = Engine(Failed, defender, attacker);
        engine.State.CurrentCreature = attacker;
        engine.Combat.CurrentAttackRoll = 10;

        engine.TriggerEffect(defender, 4);

        Assert.Equal(10 + change, engine.Combat.CurrentAttackRoll);
    }

    [Theory]
    [InlineData(0x01, Failed, true)]
    [InlineData(0x01, Made, false)]
    [InlineData(0x00, Failed, false)]
    public void ADispellingTouchSendsAwayAnEvilTargetThatFailsItsSave(int flags, int roll, bool sentAway)
    {
        var toucher = ResistanceEffectTests.WithEffect(34);
        toucher.Character = toucher.Character.With(_w => { _w.Effects = [new Effect(34, 3, 0, 0), new Effect(4, 3, 0, 0)]; });
        var target = Kind(ResistanceEffectTests.Creature(1, 12), (byte)flags);
        toucher.Target = target;
        var engine = Engine(roll, toucher, target);

        engine.TriggerEffect(toucher, 34);

        Assert.Equal(sentAway, target.Character.Status == CreatureStatus.Gone);
        Assert.Equal(!sentAway, toucher.Character.Effects.Any(e => e.Id == 34));
        Assert.Equal(!sentAway, toucher.Character.Effects.Any(e => e.Id == 4));
    }

    [Fact]
    public void DisruptionDoublesTheDamageAgainstItsKindAndSendsAwayTheUndead()
    {
        var striker = ResistanceEffectTests.WithEffect(117);
        var kind = Kind(ResistanceEffectTests.Creature(1, 12), 0x02);
        var undead = Kind(ResistanceEffectTests.Creature(1, 13), 0, levelUndead: 3);
        var plain = Kind(ResistanceEffectTests.Creature(1, 14), 0);
        var engine = Engine(Failed, striker, kind, undead, plain);

        engine.State.CurrentDamage = 9;
        striker.Target = kind;
        engine.TriggerEffect(striker, 117);
        Assert.Equal(18, engine.State.CurrentDamage);
        Assert.Equal(CreatureStatus.Okay, kind.Character.Status);

        striker.Target = undead;
        engine.TriggerEffect(striker, 117);
        Assert.Equal(CreatureStatus.Gone, undead.Character.Status);

        striker.Target = plain;
        engine.State.CurrentDamage = 9;
        engine.TriggerEffect(striker, 117);
        Assert.Equal(9, engine.State.CurrentDamage);
        Assert.Equal(CreatureStatus.Okay, plain.Character.Status);
    }

    [Theory]
    [InlineData(11, false)]
    [InlineData(35, false)]
    [InlineData(52, false)]
    [InlineData(61, false)]
    [InlineData(111, false)]
    [InlineData(5, true)]
    public void MindBlankHandlerRefusesFiveEffects(byte effect, bool added)
    {
        var creature = ResistanceEffectTests.WithEffect(58);
        var engine = Engine(Failed, creature);

        // No condition fires effect 58 (fxengine.pas:331-514), so the handler is called as the source's table would.
        engine.State.CurrentEffectId = effect;
        engine.CallHandler(58, creature, null, false);

        Assert.Equal(added, engine.State.CurrentEffectId != 0);
    }

    [Fact]
    public void SnakesUseUpTheCreaturesAttacksFromTheirNumber()
    {
        var creature = ResistanceEffectTests.WithEffect(3);
        creature.Character = creature.Character.With(_w => { _w.Effects = [new Effect(3, 5, 5, 0)]; });
        creature.AttacksLeft1 = 1;
        creature.AttacksLeft2 = 1;
        creature.Initiative = 4;
        var engine = Engine(Failed, creature);

        engine.TriggerEffect(creature, 3);

        Assert.Equal(3, creature.Character.Effects.Single(e => e.Id == 3).Strength);
        Assert.Equal(0, creature.Initiative);
    }

    [Fact]
    public void TheSnakesEndWhenTheirNumberIsSpent()
    {
        var creature = ResistanceEffectTests.WithEffect(3);
        creature.Character = creature.Character.With(_w => { _w.Effects = [new Effect(3, 5, 2, 0)]; });
        creature.AttacksLeft1 = 1;
        creature.AttacksLeft2 = 1;
        var engine = Engine(Failed, creature);

        engine.TriggerEffect(creature, 3);

        Assert.DoesNotContain(creature.Character.Effects, e => e.Id == 3);
    }
}
