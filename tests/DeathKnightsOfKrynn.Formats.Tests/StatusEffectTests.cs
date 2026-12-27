using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;
using DeathKnightsOfKrynn.Formats.Scripting;
using Xunit;

namespace DeathKnightsOfKrynn.Formats.Tests;

// Expectations come from effhndlr.pas (DKK): EffSilence 846-862, EffWeakened 947-950, EffConfusion 1000-1034, EffHasted 1050-1062,
// EffSlowed 1108-1115, EffDragonFear 1424-1446, EffBerserk 1486-1511, EffGhoulPara 1572-1576, EffFear 1756-1765,
// EffConfusedBerserk 1717-1736 and EffSmokeBlinds 1686-1715; effect ids from includes/c_effect.pas.
public sealed class StatusEffectTests
{
    private const int Failed = 1;
    private const int Made = 20;

    private static EffectEngine Engine(bool inCombat, int[] rolls, params RoundCreature[] creatures)
    {
        var arena = new CombatArena(Enumerable.Repeat((byte)5, CombatArena.Width * CombatArena.Height).ToArray());
        return new FightAiServices(creatures, new CombatState(arena, [], [], [], []) { InCombat = inCombat },
            ResistanceEffectTests.Table(), 0, 0, 0, new CombatRollsTests.Scripted(rolls)).Effects;
    }

    private static RoundCreature With(RoundCreature creature, params Effect[] effects)
    {
        creature.Character = creature.Character.With(_w => { _w.Effects = effects; });
        return creature;
    }

    [Theory]
    [InlineData(40, 30)]
    [InlineData(7, 6)]
    [InlineData(3, 3)]
    public void WeakenedTakesAQuarterOffTheDamage(int damage, int expected)
    {
        var creature = ResistanceEffectTests.WithEffect(29);
        var engine = Engine(true, [Failed], creature);
        engine.State.CurrentDamage = (byte)damage;

        engine.Trigger(4, creature);

        Assert.Equal(expected, engine.State.CurrentDamage);
    }

    [Fact]
    public void SlowedHalvesTheRatesUnlessItIsBeingRemoved()
    {
        var creature = ResistanceEffectTests.WithEffect(42);
        var engine = Engine(true, [Failed], creature);
        engine.State.AdjustedAttackRate = 8;
        engine.State.MovementRate = 13;

        engine.Trigger(18, creature);
        Assert.Equal((4, 6), (engine.State.AdjustedAttackRate, engine.State.MovementRate));

        engine.CallHandler(42, creature, null, true);
        Assert.Equal((4, 6), (engine.State.AdjustedAttackRate, engine.State.MovementRate));
    }

    [Fact]
    public void HasteDoublesTheRatesAndAgesTheCreatureOnlyOnce()
    {
        var creature = ResistanceEffectTests.WithEffect(39);
        var age = creature.Character.Identity.Age;
        var engine = Engine(true, [Failed], creature);
        engine.State.AdjustedAttackRate = 100;
        engine.State.MovementRate = 6;

        engine.Trigger(18, creature);
        engine.Trigger(18, creature);

        Assert.Equal(age + 1, creature.Character.Identity.Age);
        Assert.Equal(1, engine.State.AgePassFlag);
        Assert.Equal(0x10, creature.Character.Effects.Single(e => e.Id == 39).Strength);
        Assert.Equal(144, engine.State.AdjustedAttackRate); // 100 doubled twice wraps as a Byte
        Assert.Equal(24, engine.State.MovementRate);
    }

    [Fact]
    public void SilenceStopsCastingAndItemsInCombatAndEndsACastSpell()
    {
        var creature = ResistanceEffectTests.WithEffect(21);
        creature.CanCast = true;
        creature.CanUseItem = true;
        creature.SpellCast = 7;
        creature.Initiative = 4;
        var engine = Engine(true, [Failed], creature);

        engine.TriggerEffect(creature, 21);

        Assert.False(creature.CanCast);
        Assert.False(creature.CanUseItem);
        Assert.Equal(0, creature.Initiative);
    }

    // effhndlr.pas:853-857: "is silenced" when the creature could use items, and "lost a spell" for a spell it was casting, each with a pause.
    [Fact]
    public void SilencePrintsWhatItTookAway()
    {
        var creature = ResistanceEffectTests.WithEffect(21);
        creature.CanUseItem = true;
        creature.SpellCast = 7;
        var engine = Engine(true, [Failed], creature);

        engine.TriggerEffect(creature, 21);

        Assert.Equal(["is silenced", "lost a spell"], ((CombatCueLog)engine.Messages).Cues.Select(cue => cue.Text));
    }

    // effhndlr.pas:1055: the first haste ages the creature and says so.
    [Fact]
    public void HasteSaysThatTheCreatureAges()
    {
        var creature = ResistanceEffectTests.WithEffect(39);
        var engine = Engine(true, [Failed], creature);

        engine.Trigger(18, creature);
        engine.Trigger(18, creature);

        Assert.Equal(["ages"], ((CombatCueLog)engine.Messages).Cues.Select(cue => cue.Text));
    }

    [Fact]
    public void SilenceDoesNothingOutOfCombat()
    {
        var creature = ResistanceEffectTests.WithEffect(21);
        creature.CanCast = true;
        var engine = Engine(false, [Failed], creature);

        engine.TriggerEffect(creature, 21);

        Assert.True(creature.CanCast);
    }

    [Fact]
    public void WhenFearEndsTheCreatureIsItsOwnAgain()
    {
        var creature = ResistanceEffectTests.WithEffect(111);
        creature.Panicked = true;
        creature.Character = creature.Character.With(_w => {
            _w.Identity = creature.Character.Identity.With(_w => { _w.Npc = 0xB3; });
            _w.Combat = creature.Character.Combat.With(_w => { _w.QuickFight = 1; });
         });
        var engine = Engine(true, [Failed], creature);

        engine.RemoveEffect(creature, 111);
        Assert.Equal(0xB3, creature.Character.Identity.Npc); // the effect was added without the on-remove mark

        creature.Character = creature.Character.With(_w => { _w.Effects = [new Effect(111, 3, 0, 1)]; });
        engine.RemoveEffect(creature, 111);

        Assert.Equal(0, creature.Character.Identity.Npc);
        Assert.Equal(0, creature.Character.Combat.QuickFight);
        Assert.False(creature.Panicked);
    }

    [Fact]
    public void BerserkAttacksTheNearestCreatureForTheOtherSideAndCannotCast()
    {
        var berserk = With(ResistanceEffectTests.Creature(0, 10), new Effect(77, 1, 0, 1));
        berserk.CanCast = true;
        var far = ResistanceEffectTests.Creature(1, 20);
        var near = ResistanceEffectTests.Creature(1, 13);
        var engine = Engine(true, [Failed], berserk, far, near);

        engine.TriggerEffect(berserk, 77);

        Assert.Same(near, berserk.Target);
        Assert.Equal(0, berserk.Character.Combat.Side); // the other side from the target's
        Assert.False(berserk.CanCast);
        Assert.Equal(0xB3, berserk.Character.Identity.Npc);
        Assert.Equal(1, berserk.Character.Combat.QuickFight);
    }

    [Fact]
    public void BerserkInAMonstersHandsMakesItAnAnimatedNpc()
    {
        var berserk = With(ResistanceEffectTests.Creature(1, 10), new Effect(77, 1, 0, 1));
        berserk.Character = berserk.Character.With(_w => { _w.Identity = berserk.Character.Identity.With(_w => { _w.Npc = 0x90; }); });
        var engine = Engine(true, [Failed], berserk, ResistanceEffectTests.Creature(0, 12));

        engine.TriggerEffect(berserk, 77);

        Assert.Equal(0xB2, berserk.Character.Identity.Npc);
        Assert.Equal(1, berserk.Character.Combat.Side);
    }

    [Fact]
    public void WhenBerserkEndsTheCreatureIsThePlayersAgain()
    {
        var berserk = With(ResistanceEffectTests.Creature(1, 10), new Effect(77, 1, 0, 1));
        berserk.Character = berserk.Character.With(_w => {
            _w.Identity = berserk.Character.Identity.With(_w => { _w.Npc = 0xB3; });
            _w.Combat = berserk.Character.Combat.With(_w => { _w.QuickFight = 1; });
         });
        var engine = Engine(true, [Failed], berserk);

        engine.RemoveEffect(berserk, 77);

        Assert.Equal(0, berserk.Character.Combat.Side);
        Assert.Equal(0, berserk.Character.Identity.Npc);
        Assert.Equal(0, berserk.Character.Combat.QuickFight);
    }

    [Fact]
    public void ABerserkCreatureAloneInTheArenaKeepsItsSide()
    {
        var berserk = With(ResistanceEffectTests.Creature(1, 10), new Effect(77, 1, 0, 1));
        var engine = Engine(true, [Failed], berserk);

        engine.TriggerEffect(berserk, 77);

        Assert.Null(berserk.Target);
        Assert.Equal(1, berserk.Character.Combat.Side);
    }

    [Fact]
    public void ConfusedBerserkReturnsToTheSideInItsStrengthWhenItEnds()
    {
        var creature = With(ResistanceEffectTests.Creature(1, 10), new Effect(107, 1, 0, 1));
        var engine = Engine(false, [Failed], creature);

        engine.CallHandler(107, creature, creature.Character.Effects[0], false);

        // Out of combat: the else branch, the side from the effect's strength (0).
        Assert.Equal(0, creature.Character.Combat.Side);
    }

    [Fact]
    public void ConfusedBerserkInCombatFightsTheNearestCreature()
    {
        var creature = With(ResistanceEffectTests.Creature(0, 10), new Effect(107, 1, 0, 1));
        var other = ResistanceEffectTests.Creature(1, 12);
        var engine = Engine(true, [Failed], creature, other);

        engine.CallHandler(107, creature, creature.Character.Effects[0], false);

        Assert.Same(other, creature.Target);
        Assert.Equal(0, creature.Character.Combat.Side);
        Assert.Equal(0xB3, creature.Character.Identity.Npc);
    }

    [Fact]
    public void ConfusionThatRollsLowMakesTheCreatureFlee()
    {
        var creature = With(ResistanceEffectTests.Creature(0, 10), new Effect(35, 5, 0, 0));
        var engine = Engine(true, [5, Failed], creature);

        engine.TriggerEffect(creature, 35);

        Assert.DoesNotContain(creature.Character.Effects, e => e.Id == 35);
        Assert.Contains(creature.Character.Effects, e => e.Id == 111 && e.Duration == 10);
        Assert.True(creature.Panicked);
        Assert.Equal(0xB3, creature.Character.Identity.Npc);
        Assert.Null(creature.Target);
    }

    [Fact]
    public void ConfusionThatRollsMiddlingLosesTheActionsAndLastsUnlessTheCreatureSaves()
    {
        var creature = With(ResistanceEffectTests.Creature(0, 10), new Effect(35, 5, 0, 0));
        creature.Initiative = 4;
        var engine = Engine(true, [50, Failed], creature);

        engine.TriggerEffect(creature, 35);

        Assert.Equal(0, creature.Initiative);
        Assert.Contains(creature.Character.Effects, e => e.Id == 35);
    }

    [Fact]
    public void ConfusionEndsWhenTheCreatureMakesItsSave()
    {
        var creature = With(ResistanceEffectTests.Creature(0, 10), new Effect(35, 5, 0, 0));
        var engine = Engine(true, [90, Made], creature);

        engine.TriggerEffect(creature, 35);

        Assert.DoesNotContain(creature.Character.Effects, e => e.Id == 35);
    }

    [Fact]
    public void ConfusionThatRollsHighGoesBerserkForAMinute()
    {
        var creature = With(ResistanceEffectTests.Creature(0, 10), new Effect(35, 5, 0, 0));
        var other = ResistanceEffectTests.Creature(1, 12);
        var engine = Engine(true, [70, Failed], creature, other);

        engine.TriggerEffect(creature, 35);

        Assert.Contains(creature.Character.Effects, e => e.Id == 77 && e.Duration == 1);
        Assert.Same(other, creature.Target);
    }

    [Fact]
    public void ConfusionDoesNothingOutOfCombat()
    {
        var creature = With(ResistanceEffectTests.Creature(0, 10), new Effect(35, 5, 0, 0));
        var engine = Engine(false, [5, Failed], creature);

        engine.TriggerEffect(creature, 35);

        Assert.Contains(creature.Character.Effects, e => e.Id == 35);
        Assert.False(creature.Panicked);
    }

    [Fact]
    public void DragonFearTerrifiesAdjacentEnemiesThatFailTheirSavesAndNoOthers()
    {
        var dragon = With(ResistanceEffectTests.Creature(1, 10), new Effect(72, 5, 0, 0));
        var victim = ResistanceEffectTests.Creature(0, 11);
        var immune = With(ResistanceEffectTests.Creature(0, 9), new Effect(92, 5, 0, 0));
        var ally = ResistanceEffectTests.Creature(1, 10);
        ally.Y = 6;
        var distant = ResistanceEffectTests.Creature(0, 20);
        var engine = Engine(true, [Failed], dragon, victim, immune, ally, distant);

        engine.TriggerEffect(dragon, 72);

        Assert.True(victim.Panicked);
        Assert.Contains(victim.Character.Effects, e => e.Id == 111);
        Assert.Equal(0xB3, victim.Character.Identity.Npc);
        Assert.DoesNotContain(immune.Character.Effects, e => e.Id == 111);
        Assert.DoesNotContain(ally.Character.Effects, e => e.Id == 111);
        Assert.DoesNotContain(distant.Character.Effects, e => e.Id == 111);
    }

    [Fact]
    public void ACreatureThatSavesIsNotTerrified()
    {
        var dragon = With(ResistanceEffectTests.Creature(1, 10), new Effect(72, 5, 0, 0));
        var victim = ResistanceEffectTests.Creature(0, 11);
        var engine = Engine(true, [Made], dragon, victim);

        engine.TriggerEffect(dragon, 72);

        Assert.False(victim.Panicked);
        Assert.Empty(victim.Character.Effects);
    }

    [Fact]
    public void SmokeBlindsTheHardestHittingAdjacentEnemy()
    {
        var smoke = With(ResistanceEffectTests.Creature(1, 10), new Effect(106, 5, 0, 0));
        var weak = ResistanceEffectTests.Creature(0, 11);
        var strong = ResistanceEffectTests.Creature(0, 9);
        foreach (var (creature, attacks) in new[] { (weak, (byte)1), (strong, (byte)3) })
        {
            creature.AttacksLeft1 = attacks;
            creature.Character = creature.Character.With(_w => {
                _w.Combat = creature.Character.Combat.With(_w => { _w.Current = [new AttackProfile(attacks, 1, 8, 0)]; });
             });
        }

        var engine = Engine(true, [Failed], smoke, weak, strong);

        engine.TriggerEffect(smoke, 106);

        Assert.Contains(strong.Character.Effects, e => e.Id == 108);
        Assert.DoesNotContain(weak.Character.Effects, e => e.Id == 108);
    }

    [Fact]
    public void ACreatureThatSavesAgainstSmokeIsNotBlinded()
    {
        var smoke = With(ResistanceEffectTests.Creature(1, 10), new Effect(106, 5, 0, 0));
        var target = ResistanceEffectTests.Creature(0, 11);
        target.AttacksLeft1 = 1;
        target.Character = target.Character.With(_w => { _w.Combat = target.Character.Combat.With(_w => { _w.Current = [new AttackProfile(1, 1, 8, 0)]; }); });
        var engine = Engine(true, [Made], smoke, target);

        engine.TriggerEffect(smoke, 106);

        Assert.Empty(target.Character.Effects);
    }

    [Theory]
    [InlineData(Race.Human, true)]
    [InlineData(Race.HalfElf, true)]
    [InlineData(Race.QualinestiElf, false)]
    [InlineData(Race.SilvanestiElf, false)]
    public void AGhoulParalyzesEveryoneButElves(Race race, bool held)
    {
        var ghoul = ResistanceEffectTests.WithEffect(88);
        var target = ResistanceEffectTests.Creature(0, 11, race);
        ghoul.Target = target;
        var engine = Engine(true, [Failed], ghoul, target);

        engine.Trigger(2, ghoul);

        Assert.Equal(held, target.Character.Effects.Any(e => e.Id == 52));
    }
}
