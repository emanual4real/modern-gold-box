using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;
using Xunit;

namespace DeathKnightsOfKrynn.Formats.Tests;

// Expectations come from cbtacts.pas (DKK): SweepAttack 611, CombatTurnUndead 681, FindTurnUndeadTarget 747, UseLeadership 2205 and
// LeadershipRoll 2188; gdconsts.pas:240 turnUndeadTable.
public sealed class CombatSpecialActionsTests
{
    private static AttackResolverTests.Services? lastServices;

    private static (CombatSpecialActions Actions, RoundCreature[] Creatures) Setup(int roll, RoundCreature[] creatures)
    {
        lastServices = new AttackResolverTests.Services();
        var arena = new CombatArena(Enumerable.Repeat((byte)5, CombatArena.Width * CombatArena.Height).ToArray());
        var state = new CombatState(arena, [], [], [], []) { InCombat = true, RoundNumber = 3 };
        var random = new CombatRollsTests.Scripted([roll]);
        var finder = new TargetFinder(arena, creatures, random, new NoTargetVeto());
        var attacks = new AttackResolver(state, finder, AttackResolverTests.Table(), 0, random, lastServices);
        return (new CombatSpecialActions(finder, attacks, random), creatures);
    }

    private static RoundCreature Undead(int x, sbyte level, sbyte side = 1)
    {
        var undead = AttackResolverTests.At(side, x, 10);
        undead.Character = undead.Character.With(_w => { _w.Combat = undead.Character.Combat.With(_w => { _w.LevelUndead = level; }); });
        return undead;
    }

    private static RoundCreature Cleric(int level, sbyte deity = 0)
    {
        var cleric = AttackResolverTests.At(0, 5, 10);
        var levels = new sbyte[] { (sbyte)level, 0, 0, 0, 0, 0, 0, 0 };
        cleric.Character = cleric.Character.With(_w => {
            _w.Progression = cleric.Character.Progression.With(_w => { _w.ClassLevels = levels; });
            _w.Identity = cleric.Character.Identity.With(_w => { _w.Deity = deity; });
         });
        return cleric;
    }

    [Fact]
    public void ThePickIsTheHighestUndeadLevelUnderTheCapAndAnEarlierOneOfEqualLevelStays()
    {
        var cleric = Cleric(5);
        var weak = Undead(7, 2);
        var first = Undead(8, 4);
        var second = Undead(9, 4);
        var human = Undead(10, 0);
        var (actions, _) = Setup(1, [cleric, weak, first, second, human]);
        int cap = 13;
        Assert.Same(first, actions.FindTurnUndeadTarget(cleric, ref cap));
        Assert.Equal(4, cap);
        cap = 3;
        Assert.Same(weak, actions.FindTurnUndeadTarget(cleric, ref cap));
        Assert.Equal(2, cap);
        cap = 1;
        Assert.Null(actions.FindTurnUndeadTarget(cleric, ref cap));
        Assert.Equal(0, cap);
    }

    [Fact]
    public void APanickedUndeadIsNotATarget()
    {
        var cleric = Cleric(5);
        var fled = Undead(7, 3);
        fled.Panicked = true;
        var (actions, _) = Setup(1, [cleric, fled]);
        int cap = 13;
        Assert.Null(actions.FindTurnUndeadTarget(cleric, ref cap));
    }

    [Fact]
    public void TurningMakesAnUndeadRunWhenTheRollBeatsTheTable()
    {
        // Cleric 5, column 5; a level-1 undead needs 1 there (row 1: 99, 10, 7, 4, 1, 1, ...): any roll turns it.
        var cleric = Cleric(5);
        var skeleton = Undead(7, 1);
        var (actions, _) = Setup(3, [cleric, skeleton]);
        var turned = new List<(RoundCreature, CreatureStatus)>();
        actions.PutOutOfPlay = (creature, status) => { turned.Add((creature, status)); creature.IconSize = 0; };
        Assert.True(actions.CombatTurnUndead(cleric));
        Assert.Equal([(skeleton, CreatureStatus.Running)], turned);
        Assert.Equal(1, cleric.TurnAttempts);
        Assert.Equal(0, cleric.Initiative); // EndActions
    }

    // cbtacts.pas:693-695, 710, 729 and 740: the turner's name and "turns undead...", "is turned" for each that runs, "is destroyed" for each
    // that falls, and "nothing happens" on the bottom line when none is affected.
    [Fact]
    public void TurningSaysWhatItDoes()
    {
        var cleric = Cleric(5);
        var skeleton = Undead(7, 1);
        var (actions, _) = Setup(3, [cleric, skeleton]);
        var said = new List<(RoundCreature?, string, bool)>();
        actions.Message = (creature, text, pause) => said.Add((creature, text, pause));
        actions.PutOutOfPlay = (creature, _) => creature.IconSize = 0;

        actions.CombatTurnUndead(cleric);

        Assert.Equal([(cleric, "turns undead...", true), (skeleton, "is turned", true)], said);
    }

    // cbtacts.pas:724-725: each undead affected has its panel shown.
    [Fact]
    public void TurningShowsEachAffectedUndeadsPanel()
    {
        var cleric = Cleric(5);
        var skeleton = Undead(7, 1);
        var (actions, _) = Setup(3, [cleric, skeleton]);
        var panels = new List<RoundCreature>();
        actions.ShowPanel = panels.Add;
        actions.Message = (_, _, _) => { };
        actions.PutOutOfPlay = (creature, _) => creature.IconSize = 0;

        actions.CombatTurnUndead(cleric);

        Assert.Equal([skeleton], panels);
    }

    [Fact]
    public void TurningSaysWhenNothingHappens()
    {
        var cleric = Cleric(1);
        var wight = Undead(7, 5);
        var (actions, _) = Setup(3, [cleric, wight]);
        var said = new List<string>();
        actions.Message = (_, text, _) => said.Add(text);

        actions.CombatTurnUndead(cleric);

        Assert.Equal(["turns undead...", "nothing happens"], said);
    }

    [Fact]
    public void TurningDoesNothingWhenTheTableSaysNever()
    {
        // Cleric 1, column 1; a level-5 undead needs 20 (row 5), a level-13 one 99 there; a roll of 3 fails both.
        var cleric = Cleric(1);
        var wight = Undead(7, 5);
        var (actions, _) = Setup(3, [cleric, wight]);
        var turned = 0;
        actions.PutOutOfPlay = (_, _) => turned++;
        Assert.False(actions.CombatTurnUndead(cleric));
        Assert.Equal(0, turned);
        Assert.Equal(1, cleric.TurnAttempts);
    }

    [Fact]
    public void ANegativeEntryDestroysTheUndead()
    {
        // Cleric 8, column 8: row 1 holds -1 there, so a level-1 undead is destroyed when the roll reaches 1.
        var cleric = Cleric(8);
        var skeleton = Undead(7, 1);
        var (actions, _) = Setup(3, [cleric, skeleton]);
        var downed = new List<RoundCreature>();
        actions.CreatureDowned = creature => { downed.Add(creature); creature.IconSize = 0; };
        Assert.True(actions.CombatTurnUndead(cleric));
        Assert.Equal([skeleton], downed);
        Assert.Equal(CreatureStatus.Gone, skeleton.Character.Status);
        Assert.False(skeleton.Character.Enabled);
    }

    [Fact]
    public void TheZonesColumnOffsetAndDeityMoveTheColumn()
    {
        // Cleric 2 of deity 2 is column 4, an offset of 4 takes it to 0: a level-1 undead needs 99 there and is not turned.
        var cleric = Cleric(2, deity: 2);
        var skeleton = Undead(7, 1);
        var (actions, _) = Setup(20, [cleric, skeleton]);
        actions.ColumnOffset = 4;
        Assert.False(actions.CombatTurnUndead(cleric));
        // Without the offset column 4 needs 1: turned.
        actions.ColumnOffset = 0;
        cleric.Initiative = 5;
        Assert.True(actions.CombatTurnUndead(cleric));
    }

    [Fact]
    public void AFailedLevelLowersTheCapSoALowerUndeadIsTried()
    {
        // Cleric 3, column 3, roll 4: a level-9 undead needs 99 (fails), a level-1 one needs 4 and is turned.
        var cleric = Cleric(3);
        var high = Undead(7, 9);
        var low = Undead(8, 1);
        var (actions, _) = Setup(4, [cleric, high, low]);
        var turned = new List<RoundCreature>();
        actions.PutOutOfPlay = (creature, _) => { turned.Add(creature); creature.IconSize = 0; };
        Assert.True(actions.CombatTurnUndead(cleric));
        Assert.Equal([low], turned);
    }

    private static RoundCreature Knight(sbyte order, byte charisma, byte npc = 0)
    {
        var knight = AttackResolverTests.At(0, 5, 10);
        var levels = new sbyte[] { 0, 0, 0, 0, 0, 0, 0, 3 };
        var abilities = knight.Character.Abilities.ToArray();
        abilities[5] = new AbilityScore(charisma, charisma);
        knight.Character = knight.Character.With(_w => {
            _w.Progression = knight.Character.Progression.With(_w => { _w.ClassLevels = levels; });
            _w.Identity = knight.Character.Identity.With(_w => { _w.KnightOrder = (byte)order; _w.Npc = npc; });
            _w.Abilities = abilities;
         });
        return knight;
    }

    [Theory]
    [InlineData(1, 10, 19, true)]   // 20 > 19
    [InlineData(1, 10, 20, false)]  // 20 > 20 is false
    [InlineData(2, 10, 39, true)]
    [InlineData(3, 10, 79, true)]
    [InlineData(3, 18, 84, true)]   // 80 + 5 * 5 = 105
    [InlineData(3, 18, 100, true)]  // 105 > 100
    [InlineData(0, 10, 1, false)]   // no order: base 0
    public void ALeadershipRollIsTheOrdersBasePlusFivePerCharismaOverThirteen(sbyte order, byte charisma, int d100, bool expected)
    {
        var knight = Knight(order, charisma);
        var dice = new ModernGoldBox.Core.DiceRoller(new CombatRollsTests.Scripted([d100]));
        Assert.Equal(expected, Krynn.Core.Combat.KnightLeadership.Roll(knight.Character, dice));
    }

    [Fact]
    public void LeadershipTakesAnNpcOffQuickFightAndAMonsterStaysOnIt()
    {
        var knight = Knight(3, 10);
        var npc = AttackResolverTests.At(0, 6, 10);
        npc.Character = npc.Character.With(_w => { _w.Identity = npc.Character.Identity.With(_w => { _w.Npc = 0x90; }); });
        var monster = AttackResolverTests.At(1, 7, 10);
        var (actions, creatures) = Setup(1, [knight, npc, monster]);
        var led = actions.UseLeadership(creatures);
        Assert.Equal([(knight, npc)], led);
        Assert.Equal(0, knight.Character.Combat.QuickFight);
        Assert.Equal(0, npc.Character.Combat.QuickFight);
        Assert.Equal(1, monster.Character.Combat.QuickFight);
    }

    [Fact]
    public void AnNpcKeepsQuickFightWhenTheRollFailsOrItsIntelligenceIsTooLow()
    {
        var knight = Knight(1, 10);
        var npc = AttackResolverTests.At(0, 6, 10);
        npc.Character = npc.Character.With(_w => { _w.Identity = npc.Character.Identity.With(_w => { _w.Npc = 0x90; }); });
        var (actions, creatures) = Setup(100, [knight, npc]);
        Assert.Empty(actions.UseLeadership(creatures));
        Assert.Equal(1, npc.Character.Combat.QuickFight);
    }

    [Fact]
    public void ASweepNeedsABudgetThatNothingEverSets()
    {
        var fighter = AttackResolverTests.At(0, 5, 10);
        var foe = AttackResolverTests.At(1, 6, 10);
        foe.Character = foe.Character.With(_w => { _w.Progression = foe.Character.Progression.With(_w => { _w.HighestLevel = 0; }); });
        var (actions, _) = Setup(10, [fighter, foe]);
        Assert.False(actions.SweepAttack(fighter, foe)); // sweepTargets is 0
    }

    [Fact]
    public void ASweepAttacksEachLevelZeroFoeAroundTheFighterTheChosenOneFirst()
    {
        var fighter = AttackResolverTests.At(0, 5, 10);
        var foeA = AttackResolverTests.At(1, 6, 10);
        var foeB = AttackResolverTests.At(1, 4, 10);
        var foeC = AttackResolverTests.At(1, 5, 11);
        foreach (var foe in new[] { foeA, foeB, foeC })
        {
            foe.Character = foe.Character.With(_w => { _w.Progression = foe.Character.Progression.With(_w => { _w.HighestLevel = 0; }); });
        }

        fighter.SweepTargets = 3;
        fighter.AttacksLeft1 = 1;
        var (actions, _) = Setup(10, [fighter, foeA, foeB, foeC]);
        Assert.True(actions.SweepAttack(fighter, foeB));
        Assert.Equal(3, lastServices!.Log.Count(entry => entry.StartsWith("show", StringComparison.Ordinal)));
    }
}
