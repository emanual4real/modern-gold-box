using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;
using DeathKnightsOfKrynn.Core.Magic;
using DeathKnightsOfKrynn.Formats.Scripting;
using Xunit;

namespace DeathKnightsOfKrynn.Formats.Tests;

// Expectations come from effhndlr.pas (DKK) EffDrainOne/Two and DrainLevels 1253-1380, classcal.pas 14-244, charhlp.pas
// ClassSuborderIndex 1758-1780 and ClassConAdj, viewchar.pas ClassConHpBonus, HitPointCap and AdjustLevelHitPoints, and the
// tables of gdconsts.pas.
public sealed class DrainEffectTests
{
    private static RoundCreature Victim(sbyte[] levels, int experience, byte maximum = 30, int constitution = 10, SpellBlock? spells = null,
        byte deity = 0, byte robeOrder = 0)
    {
        var creature = ResistanceEffectTests.Creature(0, 5);
        var abilities = creature.Character.Abilities.ToArray();
        abilities[4] = new AbilityScore((byte)constitution, (byte)constitution);
        creature.Character = creature.Character.With(_w => {
            _w.Abilities = abilities;
            _w.Spells = spells;
            _w.Identity = creature.Character.Identity.With(_w => { _w.Deity = (sbyte)deity; _w.RobeOrder = robeOrder; _w.KnightOrder = 1; });
            _w.Progression = creature.Character.Progression.With(_w => {
                _w.ClassLevels = levels; _w.OldClassLevels = new sbyte[8]; _w.Experience = experience; _w.OldExperience = 0;
             });
            _w.HitPoints = new HitPoints(maximum, maximum, maximum, 0, 0);
         });
        return creature;
    }

    private static (EffectEngine Engine, RoundCreature Attacker) Setup(RoundCreature victim, params int[] rolls)
    {
        var attacker = ResistanceEffectTests.Creature(1, 6);
        attacker.Target = victim;
        var arena = new CombatArena(Enumerable.Repeat((byte)5, CombatArena.Width * CombatArena.Height).ToArray());
        var engine = new FightAiServices([attacker, victim], new CombatState(arena, [], [], [], []) { InCombat = true },
            ResistanceEffectTests.Table(), 0, 0, 0, new CombatRollsTests.Scripted(rolls)).Effects;
        return (engine, attacker);
    }

    [Fact]
    public void TheTablesHaveThePascalShapes()
    {
        Assert.Equal(8, ClassTables.Thac0.Length);
        Assert.All(ClassTables.Thac0, row => Assert.Equal(19, row.Length));
        Assert.Equal(39, ClassTables.Thac0[2][0]);
        Assert.Equal(8, ClassTables.SavingThrows.Length);
        Assert.All(ClassTables.SavingThrows, cls => Assert.Equal(18, cls.Length));
        Assert.Equal([10, 13, 14, 16, 15], ClassTables.SavingThrows[0][0]);
        Assert.Equal(11, ClassTables.ClassProgression.Length);
        Assert.All(ClassTables.ClassProgression, row =>
        {
            Assert.Equal(17, row.Experience.Length);
            Assert.Equal(17, row.SpellSlots.Length);
        });
        Assert.Equal(4000, ClassTables.ClassProgression[0].Experience[0]);
        Assert.Equal(18, ClassTables.ThiefSkillBase.Length);
        Assert.Equal(7, ClassTables.ThiefSkillRaceAdjust.Length);
        Assert.Equal(11, ClassTables.ThiefSkillDexterityAdjust.Length);
        Assert.Equal(23, ClassTables.ConstitutionHitPoints.Length);
        Assert.Equal(3, ClassTables.SpellsByLevel.Length);
        Assert.Equal([1, 3, 5, 6, 8, 0, 0, 0, 0, 0], ClassTables.SpellsByLevel[0][0]);
    }

    [Fact]
    public void ClassSuborderIndexFollowsTheClassAndItsOrder()
    {
        var character = Victim([0, 0, 0, 0, 0, 0, 0, 0], 0).Character;
        Assert.Equal(0, ClassCalculator.ClassSuborderIndex(character, 0));
        Assert.Equal(1, ClassCalculator.ClassSuborderIndex(character.With(_w => { _w.Identity = character.Identity.With(_w => { _w.Deity = 5; }); }), 0));
        Assert.Equal(2, ClassCalculator.ClassSuborderIndex(character, 2));
        Assert.Equal(3, ClassCalculator.ClassSuborderIndex(character, 7)); // knight order 1
        Assert.Equal(6, ClassCalculator.ClassSuborderIndex(character, 4));
        Assert.Equal(8, ClassCalculator.ClassSuborderIndex(character, 5));
        Assert.Equal(7, ClassCalculator.ClassSuborderIndex(character.With(_w => { _w.Identity = character.Identity.With(_w => { _w.RobeOrder = 1; }); }), 5));
        Assert.Equal(9, ClassCalculator.ClassSuborderIndex(character, 6));
        Assert.Equal(10, ClassCalculator.ClassSuborderIndex(character, 3));
    }

    [Fact]
    public void TheHitPointCapAveragesTheClasses()
    {
        // Fighter 5, Constitution 10: (0 + 10) * 5 = 50. A second class, thief 4: (0 + 6) * 4 = 24; (50 + 24) div 2 = 37.
        Assert.Equal(50, ClassCalculator.HitPointCap(Victim([0, 0, 5, 0, 0, 0, 0, 0], 0).Character));
        Assert.Equal(37, ClassCalculator.HitPointCap(Victim([0, 0, 5, 0, 0, 0, 4, 0], 0).Character));
    }

    [Fact]
    public void DrainOneDropsAFighterALevel()
    {
        var victim = Victim([0, 0, 5, 0, 0, 0, 0, 0], 20000);
        var (engine, attacker) = Setup(victim, 3, 6);

        engine.TriggerEffect(attacker.With67(), 67);

        var character = victim.Character;
        Assert.Equal(4, character.Progression.ClassLevels[2]);
        Assert.Equal(5, character.Progression.OldClassLevels[2]);
        Assert.Equal(20000, character.Progression.OldExperience);
        Assert.Equal(8001 + (18001 - 8001) / 2, character.Progression.Experience); // halfway from level 4 to level 5
        // the better of two d10 rolls (3, 6) is 6 off the maximum, nothing more for Constitution 10
        Assert.Equal((24, 24, 24, 30), (character.HitPoints.Current, character.HitPoints.Maximum, character.HitPoints.BaseMaximum, character.HitPoints.OldMaximum));
        Assert.Equal(43, character.Combat.BaseThac0);
        Assert.Equal(4, character.Progression.HighestLevel);
        Assert.Equal(CreatureStatus.Okay, character.Status);
    }

    [Fact]
    public void DrainTwoDropsTwoLevels()
    {
        var victim = Victim([0, 0, 5, 0, 0, 0, 0, 0], 20000);
        var (engine, attacker) = Setup(victim, 3, 6);

        engine.TriggerEffect(attacker.With68(), 68);

        Assert.Equal(3, victim.Character.Progression.ClassLevels[2]);
        Assert.Equal(5, victim.Character.Progression.OldClassLevels[2]);
    }

    [Fact]
    public void ADrainedLevelOneCreatureIsGone()
    {
        var victim = Victim([0, 0, 1, 0, 0, 0, 0, 0], 100);
        var (engine, attacker) = Setup(victim, 3, 6);

        engine.TriggerEffect(attacker.With67(), 67);

        Assert.Equal(0, victim.Character.Progression.ClassLevels[2]);
        Assert.Equal(CreatureStatus.Gone, victim.Character.Status);
        Assert.Equal(0, victim.Character.Progression.Experience);
    }

    [Fact]
    public void TheHigherClassIsDrained()
    {
        var victim = Victim([0, 0, 3, 0, 0, 0, 5, 0], 9000);
        var (engine, attacker) = Setup(victim, 4, 4);

        engine.TriggerEffect(attacker.With67(), 67);

        Assert.Equal(3, victim.Character.Progression.ClassLevels[2]);
        Assert.Equal(4, victim.Character.Progression.ClassLevels[6]);
    }

    [Fact]
    public void ATieDrainsTheClassWithMoreExperienceForItsLevel()
    {
        var victim = Victim([0, 0, 4, 0, 0, 0, 4, 0], 9000);
        var (engine, attacker) = Setup(victim, 4, 4);
        var fighter = ClassTables.ClassProgression[2].Experience[2];
        var thief = ClassTables.ClassProgression[9].Experience[2];

        engine.TriggerEffect(attacker.With67(), 67);

        var drained = fighter > thief ? 2 : 6;
        Assert.Equal(3, victim.Character.Progression.ClassLevels[drained]);
    }

    [Fact]
    public void NoTargetDoesNothing()
    {
        var victim = Victim([0, 0, 5, 0, 0, 0, 0, 0], 20000);
        var (engine, attacker) = Setup(victim, 3, 6);
        attacker.Target = null;

        engine.TriggerEffect(attacker.With67(), 67);

        Assert.Equal(5, victim.Character.Progression.ClassLevels[2]);
    }

    [Fact]
    public void DrainingAMageForgetsTheSpellsBeyondItsSlots()
    {
        var level1 = Enumerable.Range(1, SpellTable.Count).Select(id => (byte)id)
            .First(id => SpellTable.Get(id) is { CastClass: 3, Level: 1 });
        var block = new SpellBlock(
            [.. Enumerable.Range(0, 6).Select(slot => new MemorizedSpell(slot, level1, false))],
            new byte[SpellBlock.SpellCount],
            [.. Enumerable.Range(0, 4).Select(_ => (IReadOnlyList<byte>)new byte[8])]);
        var victim = Victim([0, 0, 0, 0, 0, 3, 0, 0], 3000, spells: block, robeOrder: 2);
        var (engine, attacker) = Setup(victim, 3, 3);

        engine.TriggerEffect(attacker.With67(), 67);

        var slots = victim.Character.Spells!.Slots[3][0];
        Assert.True(slots > 0 && slots < 6);
        Assert.Equal(slots, victim.Character.Spells.Memorized.Count);
        Assert.Equal(slots, ClassCalculator.RecalcSpellSlots(victim.Character)!.Slots[3][0]);
    }

    [Fact]
    public void ARecalculationOfAClericLearnsItsSpellsAndWisdomAddsSlots()
    {
        var block = new SpellBlock([], new byte[SpellBlock.SpellCount], [.. Enumerable.Range(0, 4).Select(_ => (IReadOnlyList<byte>)new byte[8])]);
        var cleric = Victim([2, 0, 0, 0, 0, 0, 0, 0], 0, spells: block).Character;
        var abilities = cleric.Abilities.ToArray();
        abilities[2] = new AbilityScore(15, 15);
        cleric = cleric.With(_w => { _w.Abilities = abilities; });

        var result = ClassCalculator.RecalcSpellSlots(cleric)!;

        // deity 0: row 0 gives 1 first-level slot, level 2 adds none to the first (see the table); Wisdom 15 adds 2 first-level slots.
        var expected = 1 + ClassTables.ClassProgression[0].SpellSlots[0][0] + 2;
        Assert.Equal(expected, result.Slots[0][0]);
        Assert.Equal(1, result.Known[0]); // spell 1, Bless, is in the first list
    }

    [Fact]
    public void RecalcSavesTakesTheBestClassAndConstitutionBonus()
    {
        var thief = Victim([0, 0, 5, 0, 0, 0, 5, 0], 0, constitution: 25).Character;

        var saves = ClassCalculator.RecalcSaves(thief);

        var best = Enumerable.Range(0, 5).Select(i => Math.Min(ClassTables.SavingThrows[2][4][i], ClassTables.SavingThrows[6][4][i])).ToArray();
        Assert.Equal(best[0] + 4, saves[0]); // Constitution 25
        Assert.Equal(best[1], saves[1]);
    }
}

internal static class DrainTestExtensions
{
    internal static RoundCreature With67(this RoundCreature creature) => With(creature, 67);

    internal static RoundCreature With68(this RoundCreature creature) => With(creature, 68);

    private static RoundCreature With(RoundCreature creature, byte id)
    {
        creature.Character = creature.Character.With(_w => { _w.Effects = [new Effect(id, 3, 0, 0)]; });
        return creature;
    }
}
