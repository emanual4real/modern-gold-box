using ModernGoldBox.Core.Combat.Spells;
using Krynn.Core.Combat.Spells;
using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;
using DeathKnightsOfKrynn.Core.Magic;
using Xunit;

namespace DeathKnightsOfKrynn.Formats.Tests;

// Expectations come from magic.pas (DKK): SpellStinkingCloud, SpellSnakeCharm, SpellSticksToSnakes, SpellSpiritualHammer, SpellDimensionDoor,
// SpellKnock, SpellFleshToStone, SpellStoneToFlesh, CloudDispelled (1775); gdconsts.pas patchDir 1624. Terrain 5 is floor, 1 a wall, 28 cloudkill and 29 a
// stinking cloud.
public sealed class SpellAreaTests
{
    private static RoundCreature Foe(int x, int y, sbyte level = 3, sbyte side = 1)
    {
        var creature = ResistanceEffectTests.Creature(side, x);
        creature.Y = y;
        creature.Character = creature.Character.With(_w => { _w.Progression = creature.Character.Progression.With(_w => { _w.HighestLevel = level; }); });
        return creature;
    }

    private static (SpellCaster Caster, DeathKnightsOfKrynn.Core.Combat.EffectEngine Engine, RoundCreature Self, List<RoundCreature> Touched) Setup(
        int roll = 3, params RoundCreature[] others)
    {
        var self = Foe(5, 10, side: 0);
        var creatures = new[] { self }.Concat(others).ToArray();
        var engine = ResistanceEffectTests.Engine(true, roll, creatures);
        engine.State.CurrentCreature = self;
        var arena = engine.Combat.Arena;
        var shapes = new SpellShapes(arena, (x, y) => (byte)(Array.FindIndex(creatures, c => c.X == x && c.Y == y) + 1), (_, _, _) => []);
        var map = new CombatMap(engine.Combat, creatures, new CombatMovement(arena, creatures), _ => false);
        var touched = new List<RoundCreature>();
        var caster = new SpellCaster(engine, (_, _) => true, _ => false) { Shapes = shapes, Map = map, ConsiderTerrainEffects = touched.Add };
        return (caster, engine, self, touched);
    }

    [Fact]
    public void StinkingCloudCoversTheCellAroundTheTargetInPatchOrder()
    {
        var inside = Foe(10, 10);
        var edge = Foe(11, 11);
        var outside = Foe(12, 12);
        var (caster, engine, _, touched) = Setup(others: [inside, edge, outside]);
        engine.State.TargetX = 10;
        engine.State.TargetY = 10;
        engine.State.CurrentSpellIndex = 34;

        caster.SpellStinkingCloud();

        var arena = engine.Combat.Arena;
        // patchDir 8, 2, 3, 4: the cell itself, east, south-east and south.
        Assert.All(new[] { (10, 10), (11, 10), (11, 11), (10, 11) }, c => Assert.Equal(29, arena.TerrainId(c.Item1, c.Item2)));
        Assert.Equal(5, arena.TerrainId(9, 10));
        var cloud = Assert.Single(engine.Combat.Clouds);
        Assert.Equal((10, 10, (byte)6, (sbyte)6, (byte)29), (cloud.X, cloud.Y, cloud.CasterLevel, cloud.Countdown, cloud.Terrain));
        Assert.All(cloud.Covered.Take(4), Assert.True);
        Assert.All(cloud.Under.Take(4), under => Assert.Equal(5, under));
        Assert.Equal([inside, edge], touched);
        // Decision MG-5 (user, 2026-12-24): CoK's line and pause are shown in DKK too.
        var message = Assert.Single(((CombatCueLog)engine.Messages).Cues, cue => cue.Text == CombatMessageText.CreatesNoxiousCloud);
        Assert.True(message.Pause);
    }

    [Fact]
    public void CloudkillCoversNineCellsAndANewCloudGoesFirst()
    {
        var (caster, engine, _, _) = Setup();
        engine.State.TargetX = 10;
        engine.State.TargetY = 10;
        engine.State.CurrentSpellIndex = 34;
        caster.SpellStinkingCloud();
        engine.State.TargetX = 20;
        engine.State.CurrentSpellIndex = 91;

        caster.SpellStinkingCloud();

        Assert.Equal(20, engine.Combat.Clouds[0].X);
        Assert.Equal(10, engine.Combat.Clouds[1].X);
        Assert.Equal(28, engine.Combat.Arena.TerrainId(19, 9));
        Assert.Equal(28, engine.Combat.Arena.TerrainId(21, 11));
        Assert.All(engine.Combat.Clouds[0].Covered, Assert.True);
    }

    [Fact]
    public void ACloudSkipsWallsAndRemembersTheTerrainUnderIt()
    {
        var (caster, engine, _, _) = Setup();
        engine.Combat.Arena.SetTerrain(11, 10, 1);
        engine.State.TargetX = 10;
        engine.State.TargetY = 10;
        engine.State.CurrentSpellIndex = 34;

        caster.SpellStinkingCloud();

        var cloud = engine.Combat.Clouds[0];
        Assert.False(cloud.Covered[1]); // the wall, patch index 2
        Assert.Equal(1, engine.Combat.Arena.TerrainId(11, 10));
        Assert.Equal(1, cloud.Under[1]);
        Assert.True(cloud.Covered[0]);
    }

    [Fact]
    public void ACloudAtTheArenaEdgeCoversOnlyWhatIsOnTheArena()
    {
        var (caster, engine, _, _) = Setup();
        engine.State.TargetX = 0;
        engine.State.TargetY = 0;
        engine.State.CurrentSpellIndex = 91;

        caster.SpellStinkingCloud();

        var cloud = engine.Combat.Clouds[0];
        Assert.Equal(4, cloud.Covered.Count(c => c)); // the cell itself and the three cells towards the arena's middle
    }

    [Fact]
    public void ACreatureTwoCellsWideIsCaughtOnce()
    {
        var big = Foe(10, 10);
        big.IconSize = 3;
        var arena = (Func<int, int, byte>)((x, y) => 0);
        var (caster, engine, self, touched) = Setup(others: big);
        engine.State.TargetX = 10;
        engine.State.TargetY = 10;
        engine.State.CurrentSpellIndex = 34;
        // The creature lookup answers the same slot for two of the cloud's cells.
        var shapes = new SpellShapes(engine.Combat.Arena, (x, y) => (byte)((x, y) is (10, 10) or (11, 10) ? 2 : 0), (_, _, _) => []);
        caster.Shapes = shapes;

        caster.SpellStinkingCloud();

        Assert.Equal([big], touched);
    }

    [Fact]
    public void SticksToSnakesTurnsAFirstTargetBelowLevelSixIntoSnakes()
    {
        var weak = Foe(8, 10, level: 3);
        var (caster, engine, _, _) = Setup(others: weak);
        engine.State.CurrentSpellIndex = 70;
        engine.State.SpellTargets.Add(weak);

        caster.SpellSticksToSnakes();

        Assert.Contains(weak.Character.Effects, e => e.Id == 3);
    }

    [Fact]
    public void SticksToSnakesIsSmashedFlatOnAHighLevelTarget()
    {
        var strong = Foe(8, 10, level: 6);
        var (caster, engine, _, _) = Setup(others: strong);
        engine.State.CurrentSpellIndex = 70;
        engine.State.SpellTargets.Add(strong);

        caster.SpellSticksToSnakes();

        Assert.Empty(strong.Character.Effects);
    }

    // magic.pas:2224: a target of level 6 or more is told the snakes smash them flat.
    [Fact]
    public void SticksToSnakesSaysSmashesFlatOnAHighLevelTarget()
    {
        var strong = Foe(8, 10, level: 6);
        var (caster, engine, _, _) = Setup(others: strong);
        engine.State.CurrentSpellIndex = 70;
        engine.State.SpellTargets.Add(strong);

        caster.SpellSticksToSnakes();

        Assert.Equal(["smashes them flat"], ((CombatCueLog)engine.Messages).Cues.Select(cue => cue.Text));
    }

    // magic.pas:2376: the caster says it teleports.
    [Fact]
    public void DimensionDoorSaysTheCasterTeleports()
    {
        var (caster, engine, _, _) = Setup();
        engine.State.TargetX = 12;
        engine.State.TargetY = 12;

        caster.SpellDimensionDoor();

        Assert.Equal(["teleports"], ((CombatCueLog)engine.Messages).Cues.Select(cue => cue.Text));
    }

    [Fact]
    public void SpiritualHammerGivesTheEffectAndRunsItsHandler()
    {
        var target = Foe(5, 10, side: 0);
        var (caster, engine, _, _) = Setup(others: target);
        engine.State.CurrentSpellIndex = 28;
        engine.State.SpellTargets.Add(target);

        caster.SpellSpiritualHammer();

        Assert.Contains(target.Character.Effects, e => e.Id == 23);
        Assert.NotEmpty(target.Character.Items); // the handler gives a hammer
    }

    [Fact]
    public void DimensionDoorPutsTheCasterOnTheAimedCell()
    {
        var (caster, engine, self, _) = Setup();
        engine.State.TargetX = 20;
        engine.State.TargetY = 12;

        caster.SpellDimensionDoor();

        Assert.Equal((20, 12), (self.X, self.Y));
        Assert.NotEqual(0, self.IconSize);
    }

    [Fact]
    public void DimensionDoorOntoAWallLeavesTheIconSizeAtZero()
    {
        var (caster, engine, self, _) = Setup();
        engine.Combat.Arena.SetTerrain(20, 12, 1);
        engine.State.TargetX = 20;
        engine.State.TargetY = 12;

        caster.SpellDimensionDoor();

        Assert.Equal(0, self.IconSize);
    }

    [Fact]
    public void FleshToStoneStonesATargetThatFailsItsSave()
    {
        var target = Foe(8, 10);
        var (caster, engine, _, _) = Setup(others: target);
        engine.State.SpellTargets.Add(target);

        caster.SpellFleshToStone();

        Assert.Equal(CreatureStatus.Stoned, target.Character.Status);
    }

    [Fact]
    public void FleshToStoneIsResistedByASavingTarget()
    {
        var target = Foe(8, 10);
        var (caster, engine, _, _) = Setup(20, target);
        engine.State.SpellTargets.Add(target);

        caster.SpellFleshToStone();

        Assert.Equal(CreatureStatus.Okay, target.Character.Status);
    }

    [Fact]
    public void StoneToFleshRestoresAStonedTargetAndItsCell()
    {
        var target = Foe(8, 10);
        target.Character = target.Character.With(_w => { _w.Status = CreatureStatus.Stoned; _w.Enabled = false; _w.HitPoints = new HitPoints(0, 20, 20, 20, 0); });
        var (caster, engine, _, _) = Setup(others: target);
        engine.Combat.Arena.SetTerrain(8, 10, 31);
        engine.Combat.Downed.Add(new DownedBody(target, 8, 10, 5));
        engine.State.CurrentSpellIndex = 66;
        engine.State.SpellTargets.Add(target);

        caster.SpellStoneToFlesh();

        Assert.Equal(CreatureStatus.Okay, target.Character.Status);
        Assert.True(target.Character.Enabled);
        Assert.Equal(1, target.Character.HitPoints.Current);
        Assert.Empty(engine.Combat.Downed);
        Assert.Equal(5, engine.Combat.Arena.TerrainId(8, 10));
    }

    [Fact]
    public void StoneToFleshOnSomeoneNotStonedChangesNothing()
    {
        var target = Foe(8, 10);
        var (caster, engine, _, _) = Setup(others: target);
        engine.State.CurrentSpellIndex = 66;
        engine.State.SpellTargets.Add(target);

        caster.SpellStoneToFlesh();

        Assert.Equal(CreatureStatus.Okay, target.Character.Status);
    }

    [Fact]
    public void KnockAndSnakeCharmRunThroughTheRegistry()
    {
        var target = Foe(8, 10);
        var (caster, engine, _, _) = Setup(others: target);
        caster.InitSpellFns();
        engine.State.SpellTargets.Add(target);

        Assert.True(caster.CastSpell(27, true, false, () => true, () => false, () => { }, () => false)); // does nothing
        Assert.Empty(target.Character.Effects);
        caster.CastSpell(31, true, false, () => true, () => false, () => { }, () => false);
        Assert.Equal(SpellTable.Get(31)!.Value.EffectId > 0, target.Character.Effects.Count > 0);
    }

    [Theory]
    [InlineData(8, 5, 65)] // (8 - 5) * 5 + 50
    [InlineData(5, 5, 50)]
    public void ACloudsChanceToBeDispelledGrowsWithTheCasterLevel(int roll, int value, int budget)
    {
        var (caster, engine, _, _) = Setup();

        caster.CloudDispelled((byte)roll, (byte)value);

        Assert.Equal(budget, engine.State.SpellBudget);
    }

    // Decision (user, 2026-12-25): the source (magic.pas:1778-1780) used GDVars.spellCost here; the cloud's level counts instead.
    [Fact]
    public void ALowerLevelLosesTwoForEachLevelBelowTheCloud()
    {
        var (caster, engine, _, _) = Setup();
        engine.State.SpellCost = 10;

        caster.CloudDispelled(4, 7); // 50 - (7 - 4) * 2

        Assert.Equal(44, engine.State.SpellBudget);
    }

    [Fact]
    public void CloudDispelledRollsOneD100AgainstTheBudget()
    {
        var (caster, _, _, _) = Setup(roll: 3);
        Assert.True(caster.CloudDispelled(8, 5)); // 3 <= 65
        var (caster2, _, _, _) = Setup(roll: 90);
        Assert.False(caster2.CloudDispelled(8, 5)); // 90 > 65
    }
}
