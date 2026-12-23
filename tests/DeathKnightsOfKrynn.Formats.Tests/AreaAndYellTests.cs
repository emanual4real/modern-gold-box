using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;
using DeathKnightsOfKrynn.Formats.Scripting;
using Xunit;

namespace DeathKnightsOfKrynn.Formats.Tests;

// Expectations come from fxengine.pas (DKK): RemoveInvisibility 724-730, RemoveEffectWithMessage 751-760, YellTaunt 192-206,
// RefreshExplosionMap 1113-1125 and CountDownAreaEffects 1127-1183; gdconsts.pas directionX/Y and patchDir; c_terr.pas.
public sealed class AreaAndYellTests
{
    private static CombatState State() =>
        new(new CombatArena(Enumerable.Repeat((byte)5, CombatArena.Width * CombatArena.Height).ToArray()), [], [], [], []);

    private static SpellCloud Cloud(int x, int y, sbyte countdown, params int[] covered)
    {
        var cloud = new SpellCloud
        {
            X = x,
            Y = y,
            Countdown = countdown,
            Terrain = 29,
            Under = Enumerable.Range(0, 9).Select(i => (byte)(10 + i)).ToArray(),
            Covered = new bool[9],
        };
        foreach (var index in covered)
        {
            cloud.Covered[index] = true;
        }

        return cloud;
    }

    [Fact]
    public void RefreshPaintsTheCoveredCellsByPatchDirection()
    {
        var state = State();
        state.Clouds.Add(Cloud(10, 10, 3, 0, 1)); // patchDir 8 (center) and 2 (east)

        AreaEffects.RefreshExplosionMap(state);

        Assert.Equal(29, state.Arena.TerrainId(10, 10));
        Assert.Equal(29, state.Arena.TerrainId(11, 10));
        Assert.Equal(5, state.Arena.TerrainId(9, 10));
    }

    [Fact]
    public void ACloudAtTheEndPutsBackTheTerrainItCovered()
    {
        var state = State();
        state.Clouds.Add(Cloud(10, 10, 1, 0, 1));
        AreaEffects.RefreshExplosionMap(state);

        var removed = AreaEffects.CountDownAreaEffects(state, false);

        Assert.True(removed);
        Assert.Empty(state.Clouds);
        Assert.Equal(10, state.Arena.TerrainId(10, 10)); // under[1]
        Assert.Equal(11, state.Arena.TerrainId(11, 10)); // under[2]
    }

    [Fact]
    public void ALyingCreatureLeavesTheOccupiedMarker()
    {
        var state = State();
        state.Clouds.Add(Cloud(10, 10, 0, 0, 1));
        state.Downed.Add(new DownedBody(ResistanceEffectTests.Creature(0, 11), 11, 10, 5));

        AreaEffects.CountDownAreaEffects(state, false);

        Assert.Equal(10, state.Arena.TerrainId(10, 10));
        Assert.Equal(31, state.Arena.TerrainId(11, 10));
    }

    [Fact]
    public void ACloudWithTimeLeftCountsDown()
    {
        var state = State();
        var cloud = Cloud(10, 10, 3, 0);
        state.Clouds.Add(cloud);

        Assert.False(AreaEffects.CountDownAreaEffects(state, false));
        Assert.Equal(2, cloud.Countdown);
        Assert.Single(state.Clouds);
    }

    [Fact]
    public void ImmediateOnlyRemovesCloudsMarkedMinusOneAndCountsNothingDown()
    {
        var state = State();
        var kept = Cloud(10, 10, 1, 0);
        state.Clouds.Add(kept);
        state.Clouds.Add(Cloud(20, 10, -1, 0));

        Assert.True(AreaEffects.CountDownAreaEffects(state, true));

        Assert.Same(kept, Assert.Single(state.Clouds));
        Assert.Equal(1, kept.Countdown);
    }

    [Fact]
    public void ACloudAtTheArenaEdgeSkipsCellsOutsideIt()
    {
        var state = State();
        state.Clouds.Add(Cloud(0, 0, 1, 0, 5)); // patchDir 8 center and 6: (-1, +1)

        AreaEffects.CountDownAreaEffects(state, false);

        Assert.Equal(10, state.Arena.TerrainId(0, 0));
    }

    private static (EffectEngine Engine, RoundCreature Yeller, RoundCreature Enemy) Yell(int save, Action<RoundCreature>? tweak = null)
    {
        var yeller = ResistanceEffectTests.Creature(0, 5);
        var enemy = ResistanceEffectTests.Creature(1, 8);
        tweak?.Invoke(enemy);
        var engine = new FightAiServices([yeller, enemy], State(), ResistanceEffectTests.Table(), 0, 0, 0,
            new CombatRollsTests.Scripted([save])).Effects;
        return (engine, yeller, enemy);
    }

    [Fact]
    public void AYellTauntsAnEnemyThatFailsItsSave()
    {
        var (engine, yeller, enemy) = Yell(1);

        engine.YellTaunt(yeller);

        Assert.Same(yeller, engine.State.YellTarget);
        var taunt = Assert.Single(enemy.Character.Effects);
        Assert.Equal((91, 0, 255, 0), ((int)taunt.Id, (int)taunt.Duration, (int)taunt.Strength, (int)taunt.OnRemove));
        Assert.Empty(yeller.Character.Effects);
        Assert.Equal(["wants to kill " + yeller.Character.Identity.Name], ((CombatCueLog)engine.Messages).Cues.Select(cue => cue.Text));
    }

    [Fact]
    public void AYellDoesNotTauntAnEnemyThatSaves()
    {
        var (engine, yeller, enemy) = Yell(20);

        engine.YellTaunt(yeller);

        Assert.Empty(enemy.Character.Effects);
    }

    [Fact]
    public void AYellSkipsTheDullTheHelplessAndTheDown()
    {
        var (engine, yeller, enemy) = Yell(1, e => e.Character = e.Character.With(_w => {
            _w.Abilities = [.. e.Character.Abilities.Select((a, i) => i == 1 ? a.With(_w => { _w.Current = 3; }) : a)];
         }));
        engine.YellTaunt(yeller);
        Assert.Empty(enemy.Character.Effects);

        var (engine2, yeller2, helpless) = Yell(1, e => e.Character = e.Character.With(_w => { _w.Effects = [new Effect(52, 5, 0, 0)]; }));
        engine2.YellTaunt(yeller2);
        Assert.DoesNotContain(helpless.Character.Effects, effect => effect.Id == 91);

        var (engine3, yeller3, down) = Yell(1, e => e.Character = e.Character.With(_w => { _w.Status = CreatureStatus.Unconscious; }));
        engine3.YellTaunt(yeller3);
        Assert.Empty(down.Character.Effects);
    }

    [Fact]
    public void RemoveInvisibilityTakesEveryNode()
    {
        var creature = ResistanceEffectTests.Creature(0, 5);
        creature.Character = creature.Character.With(_w => { _w.Effects = [new Effect(25, 5, 0, 0), new Effect(52, 5, 0, 0), new Effect(25, 5, 0, 0)]; });
        var engine = ResistanceEffectTests.Engine(false, 1, creature);

        engine.RemoveInvisibility(creature);

        Assert.Equal(52, Assert.Single(creature.Character.Effects).Id);
    }

    [Fact]
    public void RemoveEffectWithMessageCuresAndReportsWhetherItHadTheEffect()
    {
        var creature = ResistanceEffectTests.Creature(0, 5);
        creature.Character = creature.Character.With(_w => { _w.Effects = [new Effect(52, 5, 0, 0)]; });
        var engine = ResistanceEffectTests.Engine(false, 1, creature);

        Assert.True(engine.RemoveEffectWithMessage(creature, 52));
        Assert.False(engine.RemoveEffectWithMessage(creature, 52));
        Assert.Empty(creature.Character.Effects);
        Assert.Equal(["is cured."], ((CombatCueLog)engine.Messages).Cues.Select(cue => cue.Text));
    }
}
