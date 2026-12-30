using ModernGoldBox.Core.Combat.Spells;
using Krynn.Core.Combat.Spells;
using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;
using DeathKnightsOfKrynn.Core.Magic;
using Xunit;

namespace DeathKnightsOfKrynn.Formats.Tests;

// Expectations come from magic.pas (DKK): SpellBurningHands, SpellMagicMissile, SpellShockingGrasp, SpellFireball, SpellLightningBolt, SpellHarm,
// SpellSlayLiving, SpellDeathSpell, SpellDisintegrate, SpellFireTouch, SpellIceStorm, SpellConeOfCold, SpellFlameStrike,
// SpellWandOfMagicMissiles. Every die rolls 3 and a saving throw fails (a roll of 1 or 20 is passed for the saves that make).
public sealed class SpellDamageTests
{
    private static RoundCreature Target(sbyte side, int x, int y, byte hp = 100)
    {
        var creature = ResistanceEffectTests.Creature(side, x);
        creature.Y = y;
        creature.Character = creature.Character.With(_w => { _w.HitPoints = new HitPoints(hp, hp, hp, hp, 0); });
        return creature;
    }

    private static (SpellCaster Caster, DeathKnightsOfKrynn.Core.Combat.EffectEngine Engine, RoundCreature Self, RoundCreature[] Others) Setup(
        int roll = 3, bool dungeon = true, params RoundCreature[] others)
    {
        var self = Target(0, 5, 10);
        var creatures = new[] { self }.Concat(others).ToArray();
        var engine = ResistanceEffectTests.Engine(true, roll, creatures);
        engine.State.CurrentCreature = self;
        var arena = new CombatArena(Enumerable.Repeat((byte)5, CombatArena.Width * CombatArena.Height).ToArray());
        var shapes = new SpellShapes(
            arena,
            (x, y) => (byte)(Array.FindIndex(creatures, c => c.X == x && c.Y == y) + 1),
            (x, y, range) => creatures.Select((c, i) => (c, i)).Where(p => Math.Abs(p.c.X - x) <= range && Math.Abs(p.c.Y - y) <= range)
                .Select(p => (byte)(p.i + 1)).ToArray());
        var caster = new SpellCaster(engine, (_, _) => true, _ => false) { Shapes = shapes, InDungeon = dungeon };
        return (caster, engine, self, others);
    }

    private static int Hp(RoundCreature creature) => creature.Character.HitPoints.Current;

    [Fact]
    public void BurningHandsDoesOnePointPerCasterLevel()
    {
        var foe = Target(1, 6, 10);
        var (caster, engine, _, _) = Setup(others: foe);
        engine.State.SpellTargets.Add(foe);
        engine.State.CurrentSpellIndex = 9;

        caster.SpellBurningHands();

        Assert.Equal(94, Hp(foe)); // caster level 6
        Assert.Equal(0, engine.State.ElementMask);
    }

    [Theory]
    [InlineData(15, 12)] // (6 + 1) div 2 = 3 missiles: 3d4 + 3
    [InlineData(20, 9)] // 1d8 + level
    [InlineData(74, 18)] // 6d8
    [InlineData(65, 8)] // 2d4 + 2
    [InlineData(87, 9)] // 3d10
    public void TheSingleTargetDamageSpellsRollTheirDice(int spell, int damage)
    {
        var foe = Target(1, 6, 10);
        var (caster, engine, _, _) = Setup(others: foe);
        caster.InitSpellFns();
        engine.State.SpellTargets.Add(foe);

        caster.CastSpell((byte)spell, true, false, () => true, () => false, () => { }, () => false);

        Assert.Equal(100 - damage, Hp(foe));
    }

    [Fact]
    public void FireTouchResolvesWithNoDamage()
    {
        var foe = Target(1, 6, 10);
        var (caster, engine, _, _) = Setup(others: foe);
        engine.State.SpellTargets.Add(foe);
        engine.State.CurrentSpellIndex = 98;

        caster.SpellFireTouch();

        Assert.Equal(100, Hp(foe));
        var effect = SpellTable.Get(98)!.Value.EffectId;
        Assert.Equal(effect > 0, foe.Character.Effects.Any(e => e.Id == effect));
    }

    [Theory]
    [InlineData(47, 18)] // level 6: 6d6
    [InlineData(108, 24)] // delay blast adds the level again
    [InlineData(64, 21)] // 1d3 x 2 + 1 = 7 dice
    public void FireballRollsItsDiceAndDelayBlastAddsTheLevel(int spell, int damage)
    {
        var foe = Target(1, 6, 10);
        var (caster, engine, _, _) = Setup(others: foe);
        engine.State.SpellTargets.Add(foe);
        engine.State.CurrentSpellIndex = (byte)spell;

        caster.SpellFireball();

        Assert.Equal(100 - damage, Hp(foe));
        Assert.Equal(1, engine.State.AreaSpellActive);
    }

    [Fact]
    public void OutsideADungeonFireballTakesEveryoneWithinTwoCellsOfTheTargetThoughTheCasterToo()
    {
        var near = Target(1, 9, 10);
        var far = Target(1, 20, 10);
        var (caster, engine, self, _) = Setup(dungeon: false, others: [near, far]);
        engine.State.TargetX = 7;
        engine.State.TargetY = 10;
        engine.State.SpellTargets.Add(far); // the chosen target is replaced
        engine.State.CurrentSpellIndex = 47;

        caster.SpellFireball();

        Assert.Equal(82, Hp(near));
        Assert.Equal(82, Hp(self));
        Assert.Equal(100, Hp(far));
    }

    [Fact]
    public void LightningBoltStrikesTheAimedCellAndEachCreatureAlongTheLine()
    {
        var first = Target(1, 8, 10);
        var second = Target(1, 12, 10);
        var behind = Target(1, 5, 14);
        var (caster, engine, self, _) = Setup(others: [first, second, behind]);
        engine.State.TargetX = 8;
        engine.State.TargetY = 10;
        engine.State.CurrentSpellIndex = 51;

        caster.SpellLightningBolt();

        Assert.Equal(82, Hp(first)); // 6d6 = 18, once
        Assert.Equal(82, Hp(second));
        Assert.Equal(100, Hp(behind));
        Assert.Equal(100, Hp(self));
        Assert.Equal(0x0C, engine.State.ElementMask); // the source leaves the mask set
    }

    [Fact]
    public void ConeOfColdTakesTheCreaturesOnItsRaysNotTheCaster()
    {
        var near = Target(1, 7, 10);
        var end = Target(1, 8, 10);
        var beyond = Target(1, 12, 10);
        var (caster, engine, self, _) = Setup(others: [near, end, beyond]);
        engine.State.TargetX = 8;
        engine.State.TargetY = 10;
        engine.State.CurrentSpellIndex = 92;

        caster.SpellConeOfCold();

        Assert.Equal(76, Hp(near)); // 6d4 + 6 = 24
        Assert.Equal(76, Hp(end));
        Assert.Equal(100, Hp(beyond)); // half the level (3) cells from the caster: it ends at column 8
        Assert.Equal(100, Hp(self));
    }

    [Fact]
    public void HarmLeavesTheTargetOneDieOfHitPoints()
    {
        var foe = Target(1, 6, 10, hp: 20);
        var (caster, engine, _, _) = Setup(others: foe);
        engine.State.SpellTargets.Add(foe);

        caster.SpellHarm();

        Assert.Equal(3, Hp(foe));
        Assert.Equal(0x08, engine.State.ElementMask);
    }

    [Fact]
    public void HarmOnATargetBelowTheDieWrapsAndKillsIt()
    {
        var foe = Target(1, 6, 10, hp: 2);
        var (caster, engine, _, _) = Setup(others: foe);
        engine.State.SpellTargets.Add(foe);

        caster.SpellHarm();

        Assert.NotEqual(CreatureStatus.Okay, foe.Character.Status);
    }

    [Fact]
    public void SlayLivingKillsATargetThatFailsItsSave()
    {
        var foe = Target(1, 6, 10);
        var (caster, engine, _, _) = Setup(others: foe);
        engine.State.SpellTargets.Add(foe);

        caster.SpellSlayLiving();

        Assert.Equal(CreatureStatus.Dead, foe.Character.Status);
    }

    [Fact]
    public void SlayLivingHurtsAnImmuneOrSavingTargetInstead()
    {
        var immune = Target(1, 6, 10);
        immune.Character = immune.Character.With(_w => { _w.Identity = immune.Character.Identity.With(_w => { _w.ImmunityFlags = 0x08; }); });
        var (caster, engine, _, _) = Setup(others: immune);
        engine.State.SpellTargets.Add(immune);
        caster.SpellSlayLiving();
        Assert.Equal(CreatureStatus.Okay, immune.Character.Status);
        Assert.Equal(93, Hp(immune)); // 2d8 + 1

        var saver = Target(1, 6, 10);
        var (caster2, engine2, _, _) = Setup(roll: 20, others: saver);
        engine2.State.SpellTargets.Add(saver);
        caster2.SpellSlayLiving();
        Assert.Equal(CreatureStatus.Okay, saver.Character.Status);
        Assert.Equal(83, Hp(saver)); // every die rolls its highest here (20 is kept inside the die): 16 + 1
    }

    // magic.pas:2296, 2129: KillCreature's text is the spell's own.
    [Fact]
    public void SlayLivingAndDisintegrateSayHowTheTargetDied()
    {
        var foe = Target(1, 6, 10);
        var (caster, engine, _, _) = Setup(others: foe);
        engine.State.SpellTargets.Add(foe);
        caster.SpellSlayLiving();
        AssertDied("is slain", ((CombatCueLog)engine.Messages).Cues);

        var other = Target(1, 6, 10);
        var (caster2, engine2, _, _) = Setup(others: other);
        engine2.State.SpellTargets.Add(other);
        caster2.SpellDisintegrate();
        AssertDied("disentegrates", ((CombatCueLog)engine2.Messages).Cues);
    }

    // fxengine.pas:KillCreature 208-227: the text, then CreatureDowned (the fall), then PauseOnly.
    private static void AssertDied(string text, List<CombatCue> cues)
    {
        Assert.Equal([text, "", ""], cues.Select(cue => cue.Text));
        Assert.True(cues[1].Down);
        Assert.True(cues[2].Pause);
    }

    [Fact]
    public void DisintegrateKillsOnlyATargetThatFailsItsSave()
    {
        var weak = Target(1, 6, 10);
        var (caster, engine, _, _) = Setup(others: weak);
        engine.State.SpellTargets.Add(weak);
        caster.SpellDisintegrate();
        Assert.Equal(CreatureStatus.Dead, weak.Character.Status);

        var saver = Target(1, 6, 10);
        var (caster2, engine2, _, _) = Setup(roll: 20, others: saver);
        engine2.State.SpellTargets.Add(saver);
        caster2.SpellDisintegrate();
        Assert.Equal(CreatureStatus.Okay, saver.Character.Status);
    }

    [Fact]
    public void DeathSpellSpendsItsBudgetInListOrder()
    {
        RoundCreature Of(sbyte level, byte maxHp = 30, byte immunity = 0)
        {
            var creature = Target(1, 6, 10, maxHp);
            creature.Character = creature.Character.With(_w => {
                _w.Progression = creature.Character.Progression.With(_w => { _w.HighestLevel = level; });
                _w.Identity = creature.Character.Identity.With(_w => { _w.ImmunityFlags = immunity; });
             });
            return creature;
        }

        var low = Of(0);       // cost 1
        var mid = Of(2);       // cost 8
        var big = Of(6, 60);   // cost 20: more than the 15 left
        var immune = Of(0, immunity: 0x08);
        var (caster, engine, _, _) = Setup(others: [low, mid, big, immune]);
        engine.State.SpellTargets.AddRange([low, mid, big, immune]);

        caster.SpellDeathSpell(); // budget 4d20 x 2 = 24

        Assert.Equal(CreatureStatus.Dead, low.Character.Status);
        Assert.Equal(CreatureStatus.Dead, mid.Character.Status);
        Assert.Equal(CreatureStatus.Okay, big.Character.Status);
        Assert.Equal(CreatureStatus.Okay, immune.Character.Status);
        Assert.Equal([low, mid, null, null], engine.State.SpellTargets);
    }
}
