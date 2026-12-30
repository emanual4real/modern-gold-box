using ModernGoldBox.Core.Combat.Spells;
using Krynn.Core.Combat.Spells;
using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;
using DeathKnightsOfKrynn.Core.Magic;
using Xunit;

namespace DeathKnightsOfKrynn.Formats.Tests;

// Expectations come from magic.pas (DKK): SpellCharmPerson 1380, SpellHold 1558, SpellCharmMonsters 2330, SpellFeeblemind 2493, SpellMassCharm 2562,
// SpellPowerWordBlind 2617 and the other disabling spells; InitSpellFns 2826. Every die rolls the scripted number (3 unless a test says so)
// and a saving throw of 10 is failed by a 3 and made by an 11.
public sealed class SpellDisablingTests
{
    private static RoundCreature Foe(int x, int y, Race race = Race.Human, byte typeFlags = 0, sbyte level = 3, byte maxHp = 30, byte iconDimensions = 0,
        sbyte side = 1)
    {
        var creature = ResistanceEffectTests.Creature(side, x);
        creature.Y = y;
        creature.Character = creature.Character.With(_w => {
            _w.HitPoints = new HitPoints(maxHp, maxHp, maxHp, maxHp, 0);
            _w.Identity = creature.Character.Identity.With(_w => { _w.Race = race; _w.TypeFlags = typeFlags; });
            _w.Progression = creature.Character.Progression.With(_w => { _w.HighestLevel = level; });
            _w.Appearance = creature.Character.Appearance.With(_w => { _w.IconDimensions = iconDimensions; });
         });
        return creature;
    }

    private static (SpellCaster Caster, DeathKnightsOfKrynn.Core.Combat.EffectEngine Engine, RoundCreature Self) Setup(
        int roll = 3, bool dungeon = true, bool attackHits = true, sbyte side = 0, params RoundCreature[] others)
    {
        var self = Foe(5, 10, side: side);
        self.Character = self.Character.With(_w => { _w.Combat = self.Character.Combat.With(_w => { _w.Side = side; }); });
        var creatures = new[] { self }.Concat(others).ToArray();
        var engine = ResistanceEffectTests.Engine(true, roll, creatures);
        engine.State.CurrentCreature = self;
        var arena = new CombatArena(Enumerable.Repeat((byte)5, CombatArena.Width * CombatArena.Height).ToArray());
        var shapes = new SpellShapes(
            arena,
            (x, y) => (byte)(Array.FindIndex(creatures, c => c.X == x && c.Y == y) + 1),
            (x, y, range) => []);
        return (new SpellCaster(engine, (_, _) => attackHits, _ => false) { Shapes = shapes, InDungeon = dungeon }, engine, self);
    }

    private static Effect? Find(RoundCreature creature, byte effect) => creature.Character.Effects.FirstOrDefault(e => e.Id == effect);

    private static byte EffectOf(byte spell) => SpellTable.Get(spell)!.Value.EffectId;

    [Theory]
    [InlineData(Race.Human, 0, 0, true)]
    [InlineData(Race.Monster, 0, 0, false)]
    [InlineData(Race.Monster, 0x10, 0, true)]
    public void CharmPersonOrMammalChoosesWhoCanBeCharmed(Race race, int flags, int unused, bool charmed)
    {
        var target = Foe(8, 10, race, (byte)flags);
        var (caster, engine, _) = Setup(others: target);
        engine.State.CurrentSpellIndex = 4;
        engine.State.SpellTargets.Add(target);

        caster.SpellCharmPersonOrMammal();

        Assert.Equal(charmed, Find(target, 11) is not null);
        if (charmed)
        {
            Assert.Equal(6, Find(target, 11)!.Strength & 0x9F); // casting level of a caster with no class, side 0; the handler adds bits $20 and $40
        }
    }

    // magic.pas:1333-1341: "is Charmed" after the target's name, or "is not Charmed" for one that cannot be.
    [Theory]
    [InlineData(Race.Human, "is Charmed")]
    [InlineData(Race.Monster, "is not Charmed")]
    public void CharmPersonOrMammalSaysWhetherItCharmed(Race race, string said)
    {
        var target = Foe(8, 10, race);
        var (caster, engine, _) = Setup(others: target);
        engine.State.CurrentSpellIndex = 4;
        engine.State.SpellTargets.Add(target);

        caster.SpellCharmPersonOrMammal();

        Assert.Equal(said, ((CombatCueLog)engine.Messages).Cues.Last().Text);
    }

    // magic.pas:1566, 2322: ApplyEffectToTargets shows the spell's message.
    [Fact]
    public void FaerieFireSaysTheTargetIsHighlighted()
    {
        var first = Foe(8, 10);
        var last = Foe(9, 10);
        var (caster, engine, _) = Setup(others: [first, last]);
        engine.State.CurrentSpellIndex = 79;
        engine.State.SpellTargets.AddRange([first, last]);

        caster.SpellFaerieFire();

        // DECIDED (user, 2026-12-25): the source's forced save of the last target (magic.pas:1264-1268) is a bug, fixed.
        Assert.Equal(["is highlighted", "is highlighted"], ((CombatCueLog)engine.Messages).Cues.Select(cue => cue.Text));
    }

    [Fact]
    public void ACharmByASideOneCasterCarriesTheSideInBitSeven()
    {
        var target = Foe(8, 10, side: 0);
        var (caster, engine, _) = Setup(side: 1, others: target);
        engine.State.CurrentSpellIndex = 4;
        engine.State.SpellTargets.Add(target);

        caster.SpellCharmPersonOrMammal();

        Assert.Equal(6 + 128, Find(target, 11)!.Strength & 0x9F); // the handler adds bits $20 and $40
    }

    [Theory]
    [InlineData(Race.Human, 0, 0, true)]
    [InlineData(Race.Monster, 0, 0, false)]
    [InlineData(Race.Monster, 0x02, 0, true)]
    [InlineData(Race.Human, 0, 2, false)]
    public void CharmPersonRefusesAMonsterWithoutTheFlagAndABigCreature(Race race, int flags, int dimensions, bool charmed)
    {
        var target = Foe(8, 10, race, (byte)flags, iconDimensions: (byte)dimensions);
        var (caster, engine, _) = Setup(others: target);
        engine.State.CurrentSpellIndex = 10;
        engine.State.SpellTargets.Add(target);

        caster.SpellCharmPerson();

        Assert.Equal(charmed, Find(target, 11) is not null);
    }

    [Fact]
    public void MassCharmTakesTargetsWhileTheirLevelsFitTwiceTheCasterLevel()
    {
        var a = Foe(8, 10, typeFlags: 2, level: 5);
        var b = Foe(9, 10, typeFlags: 2, level: 5);
        var c = Foe(10, 10, typeFlags: 2, level: 5);
        var plain = Foe(11, 10, typeFlags: 0, level: 1);
        var (caster, engine, _) = Setup(others: [plain, a, b, c]);
        engine.State.CurrentSpellIndex = 111;
        engine.State.SpellTargets.AddRange([plain, a, b, c]);

        caster.SpellMassCharm();

        Assert.Null(Find(plain, 11)); // not charmable
        Assert.NotNull(Find(a, 11)); // 5
        Assert.NotNull(Find(b, 11)); // 10
        Assert.Null(Find(c, 11)); // 15 is above the limit of 12
    }

    [Fact]
    public void HoldTakesItsSaveModifierFromTheNumberOfTargets()
    {
        var one = Foe(8, 10);
        var (caster, engine, _) = Setup(roll: 11, others: one);
        engine.State.CurrentSpellIndex = 49;
        engine.State.SpellTargets.Add(one);
        caster.SpellHold(); // -3 against a save that 11 would make
        Assert.NotNull(Find(one, EffectOf(49)));

        var three = new[] { Foe(8, 10), Foe(9, 10), Foe(10, 10) };
        var (caster3, engine3, _) = Setup(roll: 11, others: three);
        engine3.State.CurrentSpellIndex = 49;
        engine3.State.SpellTargets.AddRange(three);
        caster3.SpellHold(); // no modifier: the save is made
        Assert.All(three, t => Assert.Null(Find(t, EffectOf(49))));
    }

    [Fact]
    public void SleepSpendsAFourDicePoolInTargetOrderAndDropsTheRest()
    {
        var low = Foe(8, 10, level: 0);       // 1: 12 -> 11
        var two = Foe(9, 10, level: 2);       // 2: -> 9
        var three = Foe(10, 10, level: 3);    // 4: -> 5
        var four = Foe(11, 10, level: 4);     // 6: no
        var animated = Foe(12, 10, level: 0);
        animated.Character = animated.Character.With(_w => { _w.Status = CreatureStatus.Animated; });
        var sleeping = Foe(13, 10, level: 0);
        sleeping.Character = sleeping.Character.With(_w => { _w.Effects = [new Effect(53, 5, 0, 0)]; });
        var (caster, engine, _) = Setup(others: [low, two, three, four, animated, sleeping]);
        engine.State.CurrentSpellIndex = 21;
        engine.State.SpellTargets.AddRange([low, two, three, four, animated, sleeping]);

        caster.SpellSleep();

        var effect = EffectOf(21);
        Assert.NotNull(Find(low, effect));
        Assert.NotNull(Find(two, effect));
        Assert.NotNull(Find(three, effect));
        Assert.Null(Find(four, effect));
        Assert.Equal([low, two, three, null, null, null], engine.State.SpellTargets);
    }

    [Fact]
    public void ConfusionTakesAtMostTwoDiceOfTargets()
    {
        var targets = Enumerable.Range(0, 8).Select(i => Foe(8 + i, 10)).ToArray();
        var (caster, engine, _) = Setup(others: targets);
        engine.State.SpellTargets.AddRange(targets);

        caster.SpellConfusion(); // 2d8 = 6

        Assert.Equal(6, targets.Count(t => Find(t, 35) is not null));
        Assert.Equal(6, engine.State.SpellTargets.Count);
    }

    [Fact]
    public void FearSendsRunningTheCreaturesOfItsConeThatFailTheirSave()
    {
        var near = Foe(7, 10);
        near.Character = near.Character.With(_w => { _w.Identity = near.Character.Identity.With(_w => { _w.Npc = 0x10; }); });
        near.Target = Foe(0, 0);
        var (caster, engine, _) = Setup(others: near);
        engine.State.TargetX = 8;
        engine.State.TargetY = 10;

        caster.SpellFear();

        Assert.NotNull(Find(near, 111));
        Assert.True(near.Panicked);
        Assert.Equal(1, near.Character.Combat.QuickFight);
        Assert.Equal(0xB3, near.Character.Identity.Npc);
        Assert.Null(near.Target);
    }

    [Fact]
    public void FearLeavesACreatureThatSavesAlone()
    {
        var near = Foe(7, 10);
        var (caster, engine, _) = Setup(roll: 20, others: near);
        engine.State.TargetX = 8;
        engine.State.TargetY = 10;

        caster.SpellFear();

        Assert.Null(Find(near, 111));
        Assert.False(near.Panicked);
    }

    [Theory]
    [InlineData(CharacterClass.Fighter, true)] // +2: an 11 no longer makes the save of 10... 12 needed
    [InlineData(CharacterClass.Cleric, false)] // -1: easier
    public void FeeblemindWorsensTheTargetsSaveForTheCastOnly(CharacterClass cls, bool affected)
    {
        var target = Foe(8, 10);
        target.Character = target.Character.With(_w => { _w.Identity = target.Character.Identity.With(_w => { _w.CharacterClass = cls; }); });
        var before = target.Character.Combat.SavingThrows.ToArray();
        var (caster, engine, _) = Setup(roll: 11, others: target);
        engine.State.CurrentSpellIndex = 93;
        engine.State.SpellTargets.Add(target);

        caster.SpellFeeblemind();

        Assert.Equal(before, target.Character.Combat.SavingThrows);
        Assert.Equal(affected, Find(target, EffectOf(93)) is not null);
    }

    [Theory]
    [InlineData(20, 12)]
    [InlineData(45, 6)]
    [InlineData(75, 3)]
    [InlineData(100, 0)]
    public void PowerWordStunLastsByTheTargetsHitPoints(int hp, int minutes)
    {
        var target = Foe(8, 10, maxHp: (byte)hp);
        var (caster, engine, _) = Setup(others: target);
        engine.State.CurrentSpellIndex = 110;
        engine.State.SpellTargets.Add(target);

        caster.SpellPowerWordStun();

        var effect = Find(target, EffectOf(110));
        Assert.NotNull(effect);
        Assert.Equal(minutes, effect!.Duration);
        Assert.Equal(6, effect.Strength);
    }

    [Fact]
    public void PowerWordBlindBlindsTargetsWhileTheirMaximaFitOneHundred()
    {
        var a = Foe(8, 10, maxHp: 60);
        var b = Foe(9, 10, maxHp: 30);
        var c = Foe(10, 10, maxHp: 50);
        var huge = Foe(11, 10, maxHp: 120);
        var (caster, engine, _) = Setup(others: [a, b, c, huge]);
        engine.State.CurrentSpellIndex = 114;
        engine.State.SpellTargets.AddRange([a, b, c, huge]);

        caster.SpellPowerWordBlind();

        Assert.NotNull(Find(a, 33));
        Assert.NotNull(Find(b, 33));
        Assert.Null(Find(c, 33)); // 140 is above 100
        Assert.Null(Find(huge, 33));
    }

    [Fact]
    public void EntangleOnlyWorksOutsideADungeon()
    {
        var target = Foe(8, 10);
        var (inside, engine, _) = Setup(others: target);
        engine.State.SpellTargets.Add(target);
        inside.SpellEntangle();
        Assert.Null(Find(target, 6));

        var (outside, engine2, _) = Setup(dungeon: false, others: target);
        engine2.State.SpellTargets.Add(target);
        outside.SpellEntangle();
        Assert.NotNull(Find(target, 6));
    }

    [Fact]
    public void IrresistibleDanceNeedsAnAttackThatHits()
    {
        var target = Foe(8, 10);
        var (hit, engine, _) = Setup(others: target);
        engine.State.SpellTargets.Add(target);
        hit.SpellIrresistibleDance();
        Assert.NotNull(Find(target, 6));
        Assert.NotNull(Find(target, 57));

        var other = Foe(8, 10);
        var (miss, engine2, _) = Setup(attackHits: false, others: other);
        engine2.State.SpellTargets.Add(other);
        miss.SpellIrresistibleDance();
        Assert.Empty(other.Character.Effects);
    }

    [Fact]
    public void HasteHelpsTheCastersSideAndSlowHindersTheEnemy()
    {
        var friend = Foe(6, 10, side: 0);
        var foe = Foe(9, 10, side: 1);
        var (caster, engine, self) = Setup(others: [friend, foe]);
        engine.State.CurrentSpellIndex = 48;
        engine.State.SpellTargets.AddRange([self, friend, foe]);
        caster.SpellHaste();
        Assert.NotNull(Find(friend, EffectOf(48)));
        Assert.Null(Find(foe, EffectOf(48)));

        var friend2 = Foe(6, 10, side: 0);
        var foe2 = Foe(9, 10, side: 1);
        var (caster2, engine2, self2) = Setup(others: [friend2, foe2]);
        engine2.State.CurrentSpellIndex = 55;
        engine2.State.SpellTargets.AddRange([self2, friend2, foe2]);
        caster2.SpellSlow();
        Assert.Null(Find(friend2, EffectOf(55)));
        Assert.NotNull(Find(foe2, EffectOf(55)));
    }

    [Fact]
    public void PotionOfSpeedOnlyLiftsSlowFromASlowedTarget()
    {
        var slowed = Foe(8, 10);
        slowed.Character = slowed.Character.With(_w => { _w.Effects = [new Effect(42, 5, 0, 0)]; });
        var (caster, engine, _) = Setup(others: slowed);
        engine.State.CurrentSpellIndex = 57;
        engine.State.SpellTargets.Add(slowed);
        caster.SpellPotionOfSpeed();
        Assert.Null(Find(slowed, 42));
        Assert.Null(Find(slowed, EffectOf(57)));

        var plain = Foe(8, 10);
        var (caster2, engine2, _) = Setup(others: plain);
        engine2.State.CurrentSpellIndex = 57;
        engine2.State.SpellTargets.Add(plain);
        caster2.SpellPotionOfSpeed();
        Assert.NotNull(Find(plain, EffectOf(57)));
    }

    [Theory]
    [InlineData(25)]
    [InlineData(102)]
    [InlineData(38)]
    [InlineData(61)]
    [InlineData(79)]
    public void TheSimpleDisablingSpellsRunThroughTheRegistry(int spell)
    {
        var target = Foe(8, 10);
        var other = Foe(9, 10);
        var (caster, engine, _) = Setup(others: [target, other]);
        caster.InitSpellFns();
        engine.State.SpellTargets.AddRange([target, other]);

        caster.CastSpell((byte)spell, true, false, () => true, () => false, () => { }, () => false);

        Assert.NotNull(Find(target, EffectOf((byte)spell)));
    }
}
