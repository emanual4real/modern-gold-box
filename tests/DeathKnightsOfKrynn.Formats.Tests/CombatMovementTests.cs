using ModernGoldBox.Core.Items;
using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;
using DeathKnightsOfKrynn.Formats.Scripting;
using Xunit;

namespace DeathKnightsOfKrynn.Formats.Tests;

// Expectations come from cbtmap.pas (DKK) ProbeDirection 495-534 and BuildArenaArrays 269-286, pathing.pas WalkLine 166-200,
// cbtacts.pas CombatMoveCreature 425-472 and GuardersAttack 402-423, and gdconsts.pas:directionX/Y, terrain 1501-1560.
public sealed class CombatMovementTests
{
    private const byte Open = 5;
    private const byte Wall = 1;
    private const byte Rough = 26;
    private const byte Cloudkill = 28;
    private const byte StinkingCloud = 29;

    private static RoundCreature Creature(sbyte side, int x, int y, byte size = 1)
    {
        var character = CombatRollsTests.Character(saves: 10);
        return new RoundCreature(character.With(_w => {
            _w.Enabled = true;
            _w.Combat = character.Combat.With(_w => { _w.Side = side; });
         }))
        {
            X = x,
            Y = y,
            IconSize = size,
        };
    }

    private static CombatArena Arena(params (int X, int Y, byte Terrain)[] cells)
    {
        var bytes = Enumerable.Repeat(Open, CombatArena.Width * CombatArena.Height).ToArray();
        foreach (var (x, y, terrain) in cells)
        {
            bytes[y * CombatArena.Width + x] = terrain;
        }

        return new CombatArena(bytes);
    }

    [Theory]
    [InlineData(0, 10, 9)]
    [InlineData(1, 11, 9)]
    [InlineData(2, 11, 10)]
    [InlineData(3, 11, 11)]
    [InlineData(4, 10, 11)]
    [InlineData(5, 9, 11)]
    [InlineData(6, 9, 10)]
    [InlineData(7, 9, 9)]
    public void AProbeLooksOneCellAlongTheDirection(int direction, int x, int y)
    {
        var mover = Creature(1, 10, 10);
        var other = Creature(0, x, y);
        var movement = new CombatMovement(Arena(), [mover, other]);

        // Slots count from 1; the probe reports the other creature's.
        Assert.Equal(2, movement.Probe(mover, direction).CreatureIndex);
        Assert.Equal(0, movement.Probe(mover, (direction + 1) % 8).CreatureIndex);
    }

    [Fact]
    public void AProbeOfTheCenterIgnoresTheCreatureItself()
    {
        var mover = Creature(1, 10, 10);

        Assert.Equal(0, new CombatMovement(Arena(), [mover]).Probe(mover, 8).CreatureIndex);
    }

    [Fact]
    public void AProbeOffTheArenaFindsTerrainZero()
    {
        var mover = Creature(1, 0, 0);

        var probe = new CombatMovement(Arena(), [mover]).Probe(mover, 7);

        Assert.Equal(0, probe.Terrain);
    }

    [Fact]
    public void AProbeReportsTheTerrainOfTheHighestCost()
    {
        var mover = Creature(1, 10, 10);

        // Terrain 26 costs 2 (gdconsts.pas:1501 on); open ground costs 1.
        Assert.Equal(Rough, new CombatMovement(Arena((11, 10, Rough)), [mover]).Probe(mover, 2).Terrain);
        Assert.Equal(Open, new CombatMovement(Arena(), [mover]).Probe(mover, 2).Terrain);
    }

    [Fact]
    public void AProbeFlagsTheCloudsOfBothKinds()
    {
        var mover = Creature(1, 10, 10);
        var movement = new CombatMovement(Arena((11, 10, StinkingCloud), (10, 11, Cloudkill)), [mover]);

        var east = movement.Probe(mover, 2);
        var south = movement.Probe(mover, 4);

        Assert.True(east.StinkingCloud);
        Assert.False(east.Cloudkill);
        Assert.True(south.Cloudkill);
        Assert.False(south.StinkingCloud);
    }

    [Fact]
    public void ALargeIconProbesEachOfItsCells()
    {
        // A size 4 icon covers (10,10) to (11,11); a step east reaches column 12 and a creature in its second row.
        var mover = Creature(1, 10, 10, 4);
        var other = Creature(0, 12, 11);

        Assert.Equal(2, new CombatMovement(Arena(), [mover, other]).Probe(mover, 2).CreatureIndex);
    }

    [Fact]
    public void ALaterSlotWinsACellTwoIconsShare()
    {
        var mover = Creature(1, 10, 10);
        var first = Creature(0, 11, 10);
        var second = Creature(0, 11, 10);

        Assert.Equal(3, new CombatMovement(Arena(), [mover, first, second]).Probe(mover, 2).CreatureIndex);
    }

    [Fact]
    public void ACreatureOutOfTheArenaIsNotFound()
    {
        var mover = Creature(1, 10, 10);
        var gone = Creature(0, 11, 10, 0);

        Assert.Equal(0, new CombatMovement(Arena(), [mover, gone]).Probe(mover, 2).CreatureIndex);
    }

    [Fact]
    public void ALineIsClearAcrossOpenGroundAndLeavesTheDoubledDistance()
    {
        var mover = Creature(1, 10, 10);
        var target = Creature(0, 13, 10);
        ushort distance = 5;

        Assert.True(new CombatMovement(Arena(), [mover, target]).WalkLine(mover, target, ref distance));
        Assert.Equal(6, distance);
    }

    [Fact]
    public void AWallStopsALine()
    {
        var mover = Creature(1, 10, 10);
        var target = Creature(0, 13, 10);
        ushort distance = 5;

        Assert.False(new CombatMovement(Arena((12, 10, Wall)), [mover, target]).WalkLine(mover, target, ref distance));
    }

    [Fact]
    public void ALineBeyondTheRangeIsNotClear()
    {
        var mover = Creature(1, 10, 10);
        var target = Creature(0, 20, 10);
        ushort distance = 2;

        Assert.False(new CombatMovement(Arena(), [mover, target]).WalkLine(mover, target, ref distance));
    }

    [Theory]
    [InlineData(2, 10, 8)]
    [InlineData(3, 10, 7)]
    public void AStepCostsTwoStraightAndThreeDiagonally(int direction, byte start, int left)
    {
        var mover = Creature(1, 10, 10);
        mover.Movement = start;
        mover.AttacksTaken = 3;
        mover.AttackAngles = 5;

        new CombatMovement(Arena(), [mover]).Step(mover, direction);

        Assert.Equal(left, mover.Movement);
        Assert.Equal((10 + (direction == 2 ? 1 : 1), 10 + (direction == 2 ? 0 : 1)), (mover.X, mover.Y));
        Assert.Equal(0, mover.AttacksTaken);
        Assert.Equal(0, mover.AttackAngles);
    }

    [Fact]
    public void AStepThatCostsMoreThanIsLeftTakesAllOfIt()
    {
        var mover = Creature(1, 10, 10);
        mover.Movement = 1;

        new CombatMovement(Arena(), [mover]).Step(mover, 2);

        Assert.Equal(0, mover.Movement);
    }

    [Fact]
    public void ARoughCellDoublesTheCostOfTheStep()
    {
        var mover = Creature(1, 10, 10);
        mover.Movement = 10;

        new CombatMovement(Arena((11, 10, Rough)), [mover]).Step(mover, 2);

        Assert.Equal(6, mover.Movement);
    }

    [Fact]
    public void AMonsterFacesAndStepsThroughTheServices()
    {
        var monster = Creature(1, 10, 10);
        monster.Movement = 6;
        var party = Creature(0, 20, 10);
        var services = new FightAiServices([monster, party], new CombatState(Arena(), [], [], [], []), null, 0, 0, 0,
            new CombatRollsTests.Scripted([1]));

        services.BeginStep(monster, 2, true);
        services.MoveCreature(monster);

        Assert.Equal(ModernGoldBox.Core.GridDirection.East, monster.Facing);
        Assert.Equal(11, monster.X);
        Assert.Equal(4, monster.Movement);
    }

    [Fact]
    public void AStepIsKeptForTheScreenWhenTheTurnIsShown()
    {
        // combatai.pas:367-369: showTurn is movementOption, an icon in view, or the party's side; cbtacts.pas:425-472 then draws the step.
        var monster = Creature(1, 10, 10);
        monster.Movement = 6;
        var services = new FightAiServices([monster, Creature(0, 20, 10)], new CombatState(Arena(), [], [], [], []), null, 0, 0, 0,
            new CombatRollsTests.Scripted([1]));

        services.BeginStep(monster, 2, true);
        services.MoveCreature(monster);

        var step = Assert.Single(services.MoveSteps);
        Assert.Equal((10, 10, 11, 10), (step.FromX, step.FromY, step.ToX, step.ToY));
        Assert.False(step.Quick);
    }

    // cbtacts.pas:CombatMoveCreature (425-472) draws each step when it is made, so what was said before a step is shown before it.
    [Fact]
    public void StepsAndMessagesAreShownInTheOrderTheyHappen()
    {
        var monster = Creature(1, 10, 10);
        monster.Movement = 12;
        var services = new FightAiServices([monster, Creature(0, 20, 10)], new CombatState(Arena(), [], [], [], []), null, 0, 0, 0,
            new CombatRollsTests.Scripted([1]));
        List<(int Steps, int Cues)> shown = [];
        services.Present = () => shown.Add((services.MoveSteps.Count, services.Cues.Cues.Count));

        services.BeginStep(monster, 2, true);
        services.MoveCreature(monster);
        services.Cues.CreatureMessage(monster, "attacks", false);
        services.BeginStep(monster, 2, true);
        services.MoveCreature(monster);

        Assert.Equal([(1, 0), (1, 1), (2, 1)], shown);
    }

    // cbtacts.pas:CombatMoveCreature draws only with showTurn set, and sends the step sound either way.
    [Fact]
    public void AStepOutOfSightIsKeptToBeHeardAndNotDrawn()
    {
        var monster = Creature(1, 10, 10);
        monster.Movement = 6;
        var services = new FightAiServices([monster, Creature(0, 20, 10)], new CombatState(Arena(), [], [], [], []), null, 0, 0, 0,
            new CombatRollsTests.Scripted([1]));
        services.Map.ViewOriginX = 30;
        services.Map.ViewOriginY = 0;

        services.BeginStep(monster, 2, false);
        services.MoveCreature(monster);

        Assert.False(Assert.Single(services.MoveSteps).Shown);
        Assert.Equal(11, monster.X);
    }

    // cbtacts.pas:895-910 and 533-535: a free attack shows the turn, the attacker's panel and then the mover's again.
    [Fact]
    public void AFreeAttackShowsTheTurnAndBothPanels()
    {
        var monster = Creature(1, 10, 10);
        monster.Movement = 6;
        var party = Creature(0, 9, 10);
        var services = new FightAiServices([monster, party], new CombatState(Arena(), [], [], [], []), null, 0, 0, 0,
            new CombatRollsTests.Scripted([1]));
        services.Cues.Added = () => { };
        services.Map.ViewOriginX = 30;

        services.BeginStep(monster, 2, false);
        services.MoveCreature(monster);

        Assert.Equal([party, monster], services.Cues.Cues.Where(cue => cue.Panel).Select(cue => cue.Creature));
        Assert.True(Assert.Single(services.MoveSteps).Shown);
    }

    [Fact]
    public void ADirectionTowardAMissingTargetLooksToTheOrigin()
    {
        var monster = Creature(1, 10, 10);
        var services = new FightAiServices([monster], new CombatState(Arena(), [], [], [], []), null, 0, 0, 0,
            new CombatRollsTests.Scripted([1]));

        Assert.Equal(7, services.DirectionToward(monster, null));
        Assert.Equal(2, services.DirectionToward(monster, Creature(0, 20, 10)));
    }

    [Fact]
    public void TheMapFacingIsWhatTheMachineGave()
    {
        var services = new FightAiServices([], new CombatState(Arena(), [], [], [], []), null, 0, 0, 0,
            new CombatRollsTests.Scripted([1]), mapFacing: 4);

        Assert.Equal(4, services.MapFacing);
    }

    [Fact]
    public void AiMoveAttackRunsOnTheAiItIsGiven()
    {
        // Out of initiative, the turn is over without moving.
        var monster = Creature(1, 10, 10);
        monster.Initiative = 0;
        var party = Creature(0, 20, 10);
        var services = new FightAiServices([monster, party], new CombatState(Arena(), [], [], [], []), null, 0, 0, 0,
            new CombatRollsTests.Scripted([1]));
        services.Ai = new CombatAi(services, new CombatRollsTests.Scripted([1]));

        Assert.True(services.AiMoveAttack(monster));
        Assert.Equal(10, monster.X);
    }

    [Fact]
    public void AMonsterWalksUpToThePartyAndItsTurnEnds()
    {
        var monster = Creature(1, 10, 10);
        monster.Movement = 12;
        monster.Initiative = 5;
        var party = Creature(0, 14, 10);
        var services = new FightAiServices([monster, party], new CombatState(Arena(), [], [], [], []), null, 0, 0, 0,
            new CombatRollsTests.Scripted([1]));
        var ai = new CombatAi(services, new CombatRollsTests.Scripted([1]));
        services.Ai = ai;

        ai.Control(monster);

        // Without the ITEMS table nothing can be struck, so it ends beside the target.
        Assert.Equal(13, monster.X);
        Assert.Equal(0, monster.Initiative);
    }

    // MakeAttack pushes the round limit 15 rounds on (cbtacts.pas:888-966), which shows a free attack was made.
    private static (FightAiServices Services, CombatState State) Foes(params RoundCreature[] creatures)
    {
        var state = new CombatState(Arena(), [], [], [], []) { RoundLimit = 0 };
        var items = new ModernGoldBox.Core.Items.BaseItem[129];
        return (new FightAiServices(creatures, state, new ModernGoldBox.Core.Items.BaseItemTable(items), 0, 0, 0,
            new CombatRollsTests.Scripted([1])), state);
    }

    [Fact]
    public void SteppingAwayFromAFoeGivesItAFreeAttack()
    {
        var mover = Creature(0, 10, 10);
        var foe = Creature(1, 11, 10);
        foe.Character = foe.Character.With(_w => { _w.Combat = foe.Character.Combat.With(_w => { _w.AttackRate = 1; }); });
        var (services, state) = Foes(mover, foe);

        services.BeginStep(mover, 6, false);

        Assert.NotEqual(0, state.RoundLimit);
        Assert.Equal(1, foe.AttackForm);
    }

    [Fact]
    public void SteppingAlongsideAFoeGivesItNoFreeAttack()
    {
        // From (10,10) to (10,11) the foe at (11,10) stays adjacent.
        var mover = Creature(0, 10, 10);
        var foe = Creature(1, 11, 10);
        var (services, state) = Foes(mover, foe);

        services.BeginStep(mover, 4, false);

        Assert.Equal(0, state.RoundLimit);
    }

    [Fact]
    public void AHelplessPanickedOrEntangledFoeDoesNotStrike()
    {
        foreach (var make in new Func<RoundCreature, RoundCreature>[]
                 {
                     foe => { foe.Panicked = true; return foe; },
                     foe =>
                     {
                         foe.Character = foe.Character.With(_w => { _w.Effects = [new Effect(6, 5, 0, 0)]; });
                         return foe;
                     },
                     foe =>
                     {
                         foe.Character = foe.Character.With(_w => { _w.Effects = [new Effect(31, 5, 0, 0)]; });
                         return foe;
                     },
                 })
        {
            var mover = Creature(0, 10, 10);
            var foe = make(Creature(1, 11, 10));
            var (services, state) = Foes(mover, foe);

            services.BeginStep(mover, 6, false);

            Assert.Equal(0, state.RoundLimit);
        }
    }

    [Fact]
    public void AFoeUsesTheSecondAttackFormWhenItHasNoAttackRate()
    {
        var mover = Creature(0, 10, 10);
        var foe = Creature(1, 11, 10);
        foe.Character = foe.Character.With(_w => { _w.Combat = foe.Character.Combat.With(_w => { _w.AttackRate = 0; }); });
        var (services, _) = Foes(mover, foe);

        services.BeginStep(mover, 6, false);

        Assert.Equal(2, foe.AttackForm);
    }

    private static (FightAiServices Services, RoundCreature Runner) Flight(int enemyMovement, params int[] rolls)
    {
        var runner = Creature(1, 10, 10);
        var enemy = Creature(0, 12, 10);
        // With no ITEMS table the rate is twice the current movement (CharacterMovement), then halved.
        runner.Character = runner.Character.With(_w => { _w.Combat = runner.Character.Combat.With(_w => { _w.CurrentMovement = 4; }); });
        enemy.Character = enemy.Character.With(_w => { _w.Combat = enemy.Character.Combat.With(_w => { _w.CurrentMovement = (byte)enemyMovement; }); });
        runner.Initiative = 3;
        return (new FightAiServices([runner, enemy], new CombatState(Arena(), [], [], [], []), null, 0, 0, 0,
            new CombatRollsTests.Scripted(rolls)), runner);
    }

    [Fact]
    public void AFasterCreatureGetsAway()
    {
        var (services, runner) = Flight(3, 1);

        Assert.True(services.AttemptFlee(runner));
        Assert.False(runner.Character.Enabled);
        Assert.Equal(CreatureStatus.Running, runner.Character.Status);
        Assert.Equal(0, runner.IconSize);
        Assert.Equal(0, runner.Initiative);
        var cue = Assert.Single(services.Cues.Cues);
        Assert.Equal(("got away", true), (cue.Text, cue.Pause));
    }

    [Fact]
    public void ASlowerCreatureIsBlockedButItsActionsEnd()
    {
        var (services, runner) = Flight(5, 1);

        Assert.True(services.AttemptFlee(runner));
        Assert.True(runner.Character.Enabled);
        Assert.Equal(1, runner.IconSize);
        Assert.Equal(0, runner.Initiative);
        var cue = Assert.Single(services.Cues.Cues);
        Assert.Equal(("escape is blocked", true), (cue.Text, cue.BottomLine));
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(2, false)]
    public void AnEqualPaceIsADieOfTwo(int roll, bool escapes)
    {
        var (services, runner) = Flight(4, roll);

        services.AttemptFlee(runner);

        Assert.Equal(escapes, !runner.Character.Enabled);
    }

    [Fact]
    public void WithNoEnemyInReachTheCreatureGetsAway()
    {
        var runner = Creature(1, 10, 10);
        var services = new FightAiServices([runner], new CombatState(Arena(), [], [], [], []), null, 0, 0, 0,
            new CombatRollsTests.Scripted([1]));

        services.AttemptFlee(runner);

        Assert.False(runner.Character.Enabled);
    }

    // fxengine.pas:515-586 ConsiderTerrainEffects: the dice are the saving throw d20, then the d4 of the duration.
    private static (FightAiServices Services, RoundCreature Creature) InCloud(byte terrain, sbyte level, params int[] rolls)
    {
        var creature = Creature(1, 10, 10);
        creature.Character = creature.Character.With(_w => {
            _w.Progression = creature.Character.Progression.With(_w => { _w.HighestLevel = level; });
         });
        creature.Initiative = 3;
        creature.CanCast = true;
        creature.CanUseItem = true;
        var state = new CombatState(Arena((10, 10, terrain)), [], [], [], []) { InCombat = true };
        return (new FightAiServices([creature], state, null, 0, 0, 0, new CombatRollsTests.Scripted(rolls)), creature);
    }

    [Fact]
    public void AStinkingCloudMakesACreatureThatSavesCough()
    {
        var (services, creature) = InCloud(StinkingCloud, 3, 15, 3);

        services.ConsiderTerrainEffectsAfterStep(creature);

        var cough = Assert.Single(creature.Character.Effects, effect => effect.Id == 30);
        Assert.Equal(4, cough.Duration);
        Assert.False(creature.CanCast);
        Assert.False(creature.CanUseItem);
        Assert.True(creature.Character.Enabled);
    }

    [Fact]
    public void AStinkingCloudMakesACreatureThatFailsItsSaveHelpless()
    {
        var (services, creature) = InCloud(StinkingCloud, 3, 2, 3);

        services.ConsiderTerrainEffectsAfterStep(creature);

        Assert.Contains(creature.Character.Effects, effect => effect.Id == 31);
        Assert.Equal(0, creature.Initiative);
    }

    // fxengine.pas:537-553, 1079-1081 and charhlp.pas:PrintNameStringAnim: the line comes with the effect flash and its sound.
    [Theory]
    [InlineData(15, "starts to cough")]
    [InlineData(2, "chokes and gags from nausea")]
    public void AStinkingCloudShowsItsMessageWithTheEffectFlash(int save, string text)
    {
        var (services, creature) = InCloud(StinkingCloud, 3, save, 3);

        services.ConsiderTerrainEffectsAfterStep(creature);

        var cue = Assert.Single(services.Cues.Cues, cue => cue.Text == text);
        Assert.Same(creature, cue.Creature);
        Assert.True(cue.Flash);
        Assert.True(cue.Effect);
    }

    // cbtacts.pas (DKK) 380-384: under "goes down", a creature left dying gets ", and is dying" on the panel.
    [Fact]
    public void AnAttackThatLeavesACreatureDyingSaysSo()
    {
        var (services, creature) = InCloud(0, 3);
        creature.Character.Status = CreatureStatus.Dying;

        ((IAttackServices<RoundCreature, Item>)services).CreatureDowned(creature);

        var cue = Assert.Single(services.Cues.Cues, cue => cue.Text == ", and is dying");
        Assert.True(cue.Plain);
    }

    [Fact]
    public void ACoughingCreatureLosesItsSpell()
    {
        var (services, creature) = InCloud(StinkingCloud, 3, 15, 3);
        creature.SpellCast = 5;

        services.ConsiderTerrainEffectsAfterStep(creature);

        Assert.Equal(0, creature.Initiative);
    }

    [Theory]
    [InlineData(30)]
    [InlineData(31)]
    [InlineData(99)]
    // A coughing creature is not exempt: the new cough replaces the old one (AddEffectWithMessage), so the count is as before.
    public void ACreatureAlreadyHelplessOrImmuneIsNotAffected(byte effect)
    {
        var (services, creature) = InCloud(StinkingCloud, 3, 15, 3);
        creature.Character = creature.Character.With(_w => { _w.Effects = [new Effect(effect, 5, 0, 0)]; });
        var before = creature.Character.Effects.Count;

        services.ConsiderTerrainEffectsAfterStep(creature);

        Assert.Equal(before, creature.Character.Effects.Count);
        Assert.Equal(3, creature.Initiative);
    }

    [Fact]
    public void AnUndeadCreatureIgnoresAStinkingCloud()
    {
        var (services, creature) = InCloud(StinkingCloud, 3, 15, 3);
        creature.Character = creature.Character.With(_w => {
            _w.Combat = creature.Character.Combat.With(_w => { _w.LevelUndead = 4; });
         });

        services.ConsiderTerrainEffectsAfterStep(creature);

        Assert.Empty(creature.Character.Effects);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(4)]
    public void ACloudkillKillsALowLevelCreature(sbyte level)
    {
        var (services, creature) = InCloud(Cloudkill, level, 15);

        services.ConsiderTerrainEffectsAfterStep(creature);

        Assert.False(creature.Character.Enabled);
        Assert.Equal(CreatureStatus.Dead, creature.Character.Status);
        Assert.Equal(0, creature.Character.HitPoints.Current);
        Assert.Equal(0, creature.IconSize);
        Assert.Equal(0, creature.Initiative);
        Assert.Contains(creature.Character.Effects, effect => effect.Id == 55);
    }

    [Theory]
    [InlineData(5, 15, true)]
    [InlineData(5, 8, false)]
    [InlineData(6, 15, true)]
    [InlineData(6, 2, false)]
    // The level 5 save is at -4 (modifier 252). SOURCE DEFECT kept: a negative total wraps in a byte and passes (a roll of 2).
    public void ACloudkillLetsALevelFiveOrSixCreatureSave(sbyte level, int roll, bool lives)
    {
        var (services, creature) = InCloud(Cloudkill, level, roll);

        services.ConsiderTerrainEffectsAfterStep(creature);

        Assert.Equal(lives, creature.Character.Enabled);
    }

    [Fact]
    public void ACloudkillSparesALevelSevenCreature()
    {
        var (services, creature) = InCloud(Cloudkill, 7, 2);

        services.ConsiderTerrainEffectsAfterStep(creature);

        Assert.True(creature.Character.Enabled);
    }

    [Fact]
    public void PlainGroundDoesNothingAndTheDeadAreLeftAlone()
    {
        var (services, creature) = InCloud(Open, 0, 2);
        services.ConsiderTerrainEffectsAfterStep(creature);
        Assert.True(creature.Character.Enabled);

        var (services2, dead) = InCloud(Cloudkill, 0, 2);
        dead.Character = dead.Character.With(_w => { _w.Enabled = false; });
        services2.ConsiderTerrainEffectsAfterStep(dead);
        Assert.Empty(dead.Character.Effects);
    }

    [Fact]
    public void TheEffectsThatEndAtZeroHitPointsGoOneCopyEach()
    {
        var (services, creature) = InCloud(Open, 0, 1);
        creature.Character = creature.Character.With(_w => {
            _w.Effects = [new Effect(3, 1, 0, 0), new Effect(3, 1, 0, 0), new Effect(40, 1, 0, 0), new Effect(77, 1, 0, 0)];
         });
        creature.Character = creature.Character.With(_w => {
            _w.Identity = creature.Character.Identity.With(_w => { _w.Npc = 0xB3; });
            _w.Combat = creature.Character.Combat.With(_w => { _w.Side = 1; });
         });

        services.Effects.RemoveEffectsAtZeroHitPoints(creature);

        Assert.Equal([3, 40], creature.Character.Effects.Select(effect => effect.Id).ToArray());
        // Berserk went with the list, so the animated player stays on its side.
        Assert.Equal(1, creature.Character.Combat.Side);
    }

    [Fact]
    public void AnAiStepIntoACloudkillKillsAMonster()
    {
        var (services, creature) = InCloud(Cloudkill, 2, 15);
        creature.Movement = 4;

        services.BeginStep(creature, 8, false);
        services.ConsiderTerrainEffectsAfterStep(creature);

        Assert.False(creature.Character.Enabled);
    }

    // fxengine.pas:532-533 (DKK): a creature standing in a cloud is scrolled to (put in the middle of a view it is out of).
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ACreatureInACloudIsScrolledTo(bool cloud)
    {
        var creature = Creature(1, 10, 10);
        var arena = Arena();
        if (cloud)
        {
            arena.SetTerrain(10, 10, arena.Policy.SpecialTerrains.StinkingCloud);
        }
        var services = new FightAiServices([creature], new CombatState(arena, [], [], [], []) { InCombat = true }, null, 0, 0, 0,
            new CombatRollsTests.Scripted([20]));
        services.Cues.Added = () => { };

        services.ConsiderTerrainEffectsAfterStep(creature);

        Assert.Equal(cloud, services.Cues.Cues.Any(cue => cue.Focus is { } focus && (focus.X, focus.Y, focus.Delta) == (10, 10, (byte)255)));
    }
}
