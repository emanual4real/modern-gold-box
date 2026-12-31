using ModernGoldBox.Core.Combat.Spells;
using ModernGoldBox.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;
using DeathKnightsOfKrynn.Formats.Scripting;
using Xunit;

namespace DeathKnightsOfKrynn.Formats.Tests;

// combat.pas:MoveMenu (450-540), CombatMenu (330-372) and the commands of ManualControl (285-415).
public sealed class ManualActionsTests
{
    private static RoundCreature Creature(sbyte side, int x, int y = 5, byte movement = 12)
    {
        var character = CombatRollsTests.Character(saves: 10);
        return new RoundCreature(character.With(_w => {
            _w.Enabled = true;
            _w.Identity = character.Identity.With(_w => { _w.Race = Krynn.Core.Characters.Race.Human; });
            _w.Combat = character.Combat.With(_w => { _w.Side = side; });
         }))
        {
            X = x,
            Y = y,
            IconSize = 1,
            Movement = movement,
            Initiative = 5,
        };
    }

    private static FightAiServices? lastFight;

    private static ManualActions Actions(params RoundCreature[] creatures) => Actions(0, creatures);

    private static ManualActions Actions(int undead, params RoundCreature[] creatures)
    {
        var arena = new CombatArena(Enumerable.Repeat((byte)5, CombatArena.Width * CombatArena.Height).ToArray());
        var state = new CombatState(arena, [], [], [], []) { InCombat = true };
        var fight = new FightAiServices(creatures, state, null, undead, 0, 0, new CombatRollsTests.Scripted([1]));
        lastFight = fight;
        var loop = new CombatLoop(creatures, state, new FightServices(creatures, fight, state, new CombatAi(fight, new CombatRollsTests.Scripted([1])),
            new ZoneClock(new ScriptMemory()), new ManualHook()), new CombatRollsTests.Scripted([1]));
        return new ManualActions(fight, loop, creatures);
    }

    // combat.pas:333-334: Move is offered only while the creature has movement left.
    [Fact]
    public void MoveIsOfferedOnlyWithMovementLeft()
    {
        var mover = Creature(0, 5);
        var still = Creature(0, 8, movement: 0);
        var actions = Actions(mover, still);

        Assert.Contains(0, actions.CommandChoices(mover));
        Assert.DoesNotContain(0, actions.CommandChoices(still));
        Assert.Equal([1, 5, 6, 7, 10, 11, 12], actions.CommandChoices(still));
    }

    // DECIDED (user, 2026-12-27): Cast goes once the last ready spell is cast. charhlp.pas:942-955 keeps the spell, marked to be
    // memorized again, and combat.pas:376-381 would still offer it.
    [Fact]
    public void CastIsOfferedOnlyWithASpellReady()
    {
        var caster = Creature(0, 5);
        var spent = Creature(0, 8);
        Memorize(caster, false);
        Memorize(spent, true);
        var actions = Actions(caster, spent);

        Assert.Contains(3, actions.CommandChoices(caster));
        Assert.DoesNotContain(3, actions.CommandChoices(spent));
    }

    // combat.pas:352-357: the extended keys 16 and 30 (Alt-Q and Alt-A) put every creature on quick-fight and end the turn.
    [Fact]
    public void AltQGivesEveryCreatureToTheComputer()
    {
        var first = Creature(0, 5);
        var second = Creature(0, 8);
        var actions = Actions(first, second);

        actions.QuickAll(first);

        Assert.True(actions.TurnOver);
        Assert.All(new[] { first, second }, creature => Assert.NotEqual(0, creature.Character.Combat.QuickFight));
    }

    private static void Memorize(RoundCreature creature, bool pending)
    {
        creature.Character.Spells = new DeathKnightsOfKrynn.Core.Characters.SpellBlock(
            [new DeathKnightsOfKrynn.Core.Characters.MemorizedSpell(0, 3, pending)], [], []);
        creature.CanCast = true;
    }

    // combat.pas:507-514: a free cell is stepped onto, and the move costs it from the movement (cost 1 x 2 orthogonally).
    [Fact]
    public void AnArrowStepsOntoAFreeCell()
    {
        var mover = Creature(0, 5);
        var actions = Actions(mover, Creature(1, 20));

        var outcome = actions.Move(mover, 2);

        Assert.Equal(MoveOutcome.Stepped, outcome);
        Assert.Equal(6, mover.X);
        Assert.False(actions.TurnOver);
    }

    // combat.pas:507-508: a step that costs more than the movement left is refused.
    [Fact]
    public void AStepThatCostsMoreThanTheMovementIsRefused()
    {
        var mover = Creature(0, 5, movement: 1);
        var actions = Actions(mover, Creature(1, 20));

        Assert.Equal(MoveOutcome.CantGoThere, actions.Move(mover, 2));
        Assert.Equal(5, mover.X);
    }

    // combat.pas:496: a creature in the way is attacked.
    [Fact]
    public void AnArrowAtACreatureBumpsIt()
    {
        var mover = Creature(0, 5);
        var foe = Creature(1, 6);
        var actions = Actions(mover, foe);

        Assert.Equal(MoveOutcome.Foe, actions.Move(mover, 2));
        Assert.Same(foe, actions.Foe);
    }

    // combat.pas:497-502: off the arena (terrain 0) the question is whether to flee.
    [Fact]
    public void AnArrowOffTheArenaAsksToFlee()
    {
        var mover = Creature(0, 0);
        var actions = Actions(mover, Creature(1, 20));

        Assert.Equal(MoveOutcome.AskFlee, actions.Move(mover, 6));
    }

    // combat.pas:469-477: Escape puts the creature back where the menu opened, with its movement and facing.
    [Fact]
    public void EscapeUndoesTheSteps()
    {
        var mover = Creature(0, 5);
        var actions = Actions(mover, Creature(1, 20));
        var start = actions.BeginMove(mover);
        actions.Move(mover, 2);
        actions.Move(mover, 2);

        actions.Undo(mover, start);

        Assert.Equal(5, mover.X);
        Assert.Equal(12, mover.Movement);
        Assert.Equal(start.Facing, mover.Facing);
    }

    // combat.pas:536: under 2 movement left counts as none.
    [Fact]
    public void UnderTwoMovementCountsAsNone()
    {
        var mover = Creature(0, 5, movement: 1);

        ManualActions.EndMove(mover);

        Assert.Equal(0, mover.Movement);
    }

    // charhlp.pas:1455-1462 and 1446-1453: Guard ends the creature's actions and it stands guard.
    [Fact]
    public void GuardEndsTheTurnAndGuards()
    {
        var guard = Creature(0, 5);
        var actions = Actions(guard, Creature(1, 20));

        Assert.True(actions.Guard(guard));

        Assert.True(guard.Guarding);
        Assert.Equal(0, guard.Initiative);
        Assert.True(actions.TurnOver);
    }

    // combat.pas:437-446: Quick puts the creature on quick-fight.
    [Fact]
    public void QuickSetsQuickFight()
    {
        var player = Creature(0, 5);

        ManualActions.SetQuickFight(player);

        Assert.Equal(1, player.Character.Combat.QuickFight);
    }

    // cbtacts.pas:1721-1745: the aim list is nearest first, and the creature itself heads it at distance 0.
    [Fact]
    public void TheAimListIsNearestFirst()
    {
        var archer = Creature(0, 5);
        var near = Creature(1, 7);
        var far = Creature(1, 15);
        var actions = Actions(archer, far, near);

        var (targets, _) = actions.AimTargets(archer);

        Assert.Same(near, targets[1]);
        Assert.Same(archer, targets[0]);
    }

    private static byte SpellWhere(Func<DeathKnightsOfKrynn.Core.Magic.SpellInfo, bool> match) =>
        (byte)Enumerable.Range(1, DeathKnightsOfKrynn.Core.Magic.SpellTable.Count)
            .First(id => match(DeathKnightsOfKrynn.Core.Magic.SpellTable.Get((byte)id)!.Value));

    private static void Memorize(RoundCreature creature, params byte[] spells) =>
        creature.Character = creature.Character.With(_w => {
            _w.Spells = new DeathKnightsOfKrynn.Core.Characters.SpellBlock(
                [.. spells.Select((spell, slot) => new DeathKnightsOfKrynn.Core.Characters.MemorizedSpell(slot, spell, false))], [], []);
         });

    // ViewChar.SpellMenu lists each memorized spell once; cbtacts.pas:1203-1206 refuses a camp-only one after it is picked.
    [Fact]
    public void TheSpellMenuListsEachMemorizedCombatSpellOnce()
    {
        var combat = SpellWhere(row => row.CombatOk != 0);
        var campOnly = SpellWhere(row => row.CombatOk == 0);
        var caster = Creature(0, 5);
        Memorize(caster, combat, combat, campOnly);

        Assert.Equal([combat, campOnly], Actions(caster, Creature(1, 8)).CastableSpells(caster));
        Assert.True(ManualActions.CastInCombat(combat));
        Assert.False(ManualActions.CastInCombat(campOnly));
    }

    // cbtacts.pas:1053-1063: a spell on the caster alone asks nothing; one that aims asks for the aim first.
    [Fact]
    public void ACastAsksForAnAimUntilItHasOne()
    {
        var self = SpellWhere(row => row.CombatOk != 0 && (row.Targeting & 0x0F) == 0 && row.CastingTime < 3);
        var aimed = SpellWhere(row => row.CombatOk != 0 && (row.Targeting & 0x0F) == 4 && row.CastingTime < 3);
        var caster = Creature(0, 5);
        Memorize(caster, self, aimed);
        var foe = Creature(1, 8);
        var actions = Actions(caster, foe);

        Assert.Equal(ManualActions.CastStatus.NeedAim, actions.Cast(caster, aimed, []).Status);
        Assert.False(actions.TurnOver);
        Assert.Equal(ManualActions.CastStatus.Done, actions.Cast(caster, aimed, [new(new AimResult(foe, foe.X, foe.Y), false)]).Status);
        Assert.True(actions.TurnOver);
    }

    // magic.pas:1040-1046 (via the abort of CastSpell): giving up the aim asks "abort the spell?", and a yes spends the spell.
    [Fact]
    public void GivingUpTheAimAsksToAbortAndAYesSpendsTheSpell()
    {
        var aimed = SpellWhere(row => row.CombatOk != 0 && (row.Targeting & 0x0F) == 4 && row.CastingTime < 3);
        var caster = Creature(0, 5);
        Memorize(caster, aimed);
        var actions = Actions(caster, Creature(1, 8));

        Assert.Equal(ManualActions.CastStatus.NeedAbort, actions.Cast(caster, aimed, [new(null, false)]).Status);
        Assert.Equal(ManualActions.CastStatus.Done, actions.Cast(caster, aimed, [new(null, false), new(null, true)]).Status);
        Assert.All(caster.Character.Spells!.Memorized, entry => Assert.True(entry.Pending));
    }

    // cbtacts.pas:1165-1168 (DKK): a pick already made is refused with a message and asked for again.
    [Fact]
    public void PickingTheSameTargetTwiceIsRefused()
    {
        // A spell that takes several picks: cbtacts.pas reads (targeting and 3) + 1 for the kinds that are not 0, 5 or 8 to 15.
        var several = SpellWhere(row => row.CombatOk != 0 && (row.Targeting & 0x0F) is 1 or 2 or 3 or 6 or 7);
        var caster = Creature(0, 5);
        Memorize(caster, several);
        var foe = Creature(1, 8);
        var actions = Actions(caster, foe);
        ManualActions.CastAnswer pick = new(new AimResult(foe, foe.X, foe.Y), false);
        // Begun last turn, so that it resolves now whatever its casting time.
        caster.SpellCast = several;

        Assert.Null(actions.Cast(caster, 0, [pick]).Refusal);
        var again = actions.Cast(caster, 0, [pick, pick]);

        Assert.Equal(ManualActions.CastStatus.NeedAim, again.Status);
        Assert.Equal("Already been targeted", again.Refusal);
    }

    // cbtacts.pas:1223-1235: a spell that takes time is begun, not cast, and waits for the caster's next turn.
    [Fact]
    public void ASlowSpellIsBegunAndCastOnTheNextTurn()
    {
        var slow = SpellWhere(row => row.CombatOk != 0 && row.CastingTime >= 3 && (row.Targeting & 0x0F) == 0);
        var caster = Creature(0, 5);
        Memorize(caster, slow);
        var actions = Actions(caster, Creature(1, 8));

        Assert.Equal(ManualActions.CastStatus.Done, actions.Cast(caster, slow, []).Status);
        Assert.Equal(slow, caster.SpellCast);
        Assert.False(Assert.Single(caster.Character.Spells!.Memorized).Pending);

        // combat.pas:283-287: the next turn casts it first.
        Assert.Equal(ManualActions.CastStatus.Done, actions.Cast(caster, 0, []).Status);
        Assert.Equal(0, caster.SpellCast);
        Assert.All(caster.Character.Spells!.Memorized, entry => Assert.True(entry.Pending));
    }

    // CB-8f, cbtacts.pas:1001-1047 (CoK) FindCureTarget: the hurt neighbour with the fewest hit points, and no one when all are whole.
    [Fact]
    public void CureLightWoundsGoesToTheMostHurtNeighbour()
    {
        var healer = Creature(0, 5);
        var hurt = Creature(0, 6);
        var worse = Creature(0, 4);
        var far = Creature(0, 9);
        foreach (var (creature, points) in new[] { (healer, 30), (hurt, 20), (worse, 9), (far, 1) })
        {
            creature.Character = creature.Character.With(_w => {
                _w.HitPoints = creature.Character.HitPoints.With(_w => { _w.Maximum = 30; _w.Current = (byte)points; });
            });
        }

        Actions(healer, hurt, worse, far);

        Assert.Same(worse, lastFight!.Map.FindCureTarget(healer, []));
        worse.Character.HitPoints.Current = 30;
        hurt.Character.HitPoints.Current = 30;
        Assert.Null(lastFight.Map.FindCureTarget(healer, []));
    }

    private static void Hold(RoundCreature creature, byte effect, byte charges = 2) =>
        creature.Character = creature.Character.With(_w => {
            _w.Items = [new ModernGoldBox.Core.Items.Item("Wand", 10, [0, 0, 0], 0, 0, false, 0, false, 0, 0, 0, charges, effect, 0, null)];
         });

    // viewchar.pas:762-830: an item's own spell is cast with the item (not the memorized spell lost), a combat spell ends the turn, and a charge is spent.
    [Fact]
    public void UsingAnItemCastsItsSpellEndsTheTurnAndSpendsACharge()
    {
        var self = SpellWhere(row => row.CombatOk != 0 && (row.Targeting & 0x0F) == 0 && row.CastingTime < 3);
        var user = Creature(0, 5);
        Hold(user, self);
        user.CanUseItem = true;
        var actions = Actions(user, Creature(1, 8));

        Assert.True(actions.MayUseItems(user));
        Assert.Equal([self], actions.ItemSpells(user, 0));
        Assert.Equal(ManualActions.CastStatus.Done, actions.UseItem(user, 0, self, []).Status);
        Assert.True(actions.TurnOver);
        Assert.Equal(1, user.Character.Items[0].Charges);
    }

    // viewchar.pas:781-830 for the computer (CB-8a): the item's spell is cast and a charge is spent.
    [Fact]
    public void TheComputerCastsThroughAnItemAndSpendsACharge()
    {
        var self = SpellWhere(row => row.CombatOk != 0 && (row.Targeting & 0x0F) == 0 && row.CastingTime < 3);
        var user = Creature(1, 5);
        Hold(user, self);
        Actions(user, Creature(0, 8));

        lastFight!.UseItem(user, 0);

        Assert.Equal(1, user.Character.Items[0].Charges);
    }

    // viewchar.pas:812-830 with magic.pas:1040-: while the aim is only being asked, nothing is spent; a given-up aim that is aborted still
    // ends the turn after a combat spell, and the item is spent.
    [Fact]
    public void AnItemIsSpentOnlyOnceTheAimIsAnswered()
    {
        var aimed = SpellWhere(row => row.CombatOk != 0 && (row.Targeting & 0x0F) == 4 && row.CastingTime < 3);
        var user = Creature(0, 5);
        Hold(user, aimed);
        user.CanUseItem = true;
        var actions = Actions(user, Creature(1, 8));

        Assert.Equal(ManualActions.CastStatus.NeedAim, actions.UseItem(user, 0, aimed, []).Status);
        Assert.Equal(2, user.Character.Items[0].Charges);
        Assert.Equal(ManualActions.CastStatus.NeedAbort, actions.UseItem(user, 0, aimed, [new(null, false)]).Status);
        Assert.Equal(ManualActions.CastStatus.Done, actions.UseItem(user, 0, aimed, [new(null, false), new(null, true)]).Status);
        Assert.True(actions.TurnOver);
        Assert.Equal(1, user.Character.Items[0].Charges);
    }

    // viewchar.pas:439-445: the Use choice needs canUseItem.
    [Fact]
    public void ACreatureThatCannotUseItemsIsNotOfferedUse()
    {
        var user = Creature(0, 5);
        user.CanUseItem = false;
        Assert.False(Actions(user, Creature(1, 8)).MayUseItems(user));
    }

    // combat.pas:312-319: Turn is for a cleric (or a paladin above level 2) while fewer turns were tried than there are undead.
    [Fact]
    public void TurnIsOfferedToAClericWhileThereAreUndeadLeftToTry()
    {
        var cleric = Creature(0, 5);
        cleric.Character = cleric.Character.With(_w => { _w.Progression = cleric.Character.Progression.With(_w => { _w.ClassLevels = [9, 0, 0, 0, 0, 0, 0, 0]; }); });
        var actions = Actions(1, cleric, Creature(1, 8));
        var plain = Creature(0, 6);

        Assert.True(actions.CanTurnUndead(cleric));
        Assert.False(actions.CanTurnUndead(plain));
        cleric.TurnAttempts = 1;
        Assert.False(actions.CanTurnUndead(cleric));
    }

    // cbtacts.pas:681-745: a ninth-level cleric destroys a level 1 undead on any roll (table row 1, column 9 is -1), and the turn ends.
    [Fact]
    public void ATurnDestroysAnUndeadOfLowLevelAndEndsTheTurn()
    {
        var cleric = Creature(0, 5);
        cleric.Character = cleric.Character.With(_w => { _w.Progression = cleric.Character.Progression.With(_w => { _w.ClassLevels = [9, 0, 0, 0, 0, 0, 0, 0]; }); });
        var undead = Creature(1, 8);
        undead.Character = undead.Character.With(_w => { _w.Combat = undead.Character.Combat.With(_w => { _w.LevelUndead = 1; }); });
        var actions = Actions(1, cleric, undead);

        var affected = actions.TurnUndead(cleric);

        var turned = Assert.Single(affected);
        Assert.True(turned.Destroyed);
        Assert.Equal(ModernGoldBox.Core.Characters.CreatureStatus.Gone, undead.Character.Status);
        Assert.Equal(1, cleric.TurnAttempts);
        Assert.True(actions.TurnOver);
    }

    // cbtacts.pas:741: with no undead in sight nothing happens, though the turn still ends.
    [Fact]
    public void ATurnWithNoUndeadChangesNothingButEndsTheTurn()
    {
        var cleric = Creature(0, 5);
        cleric.Character = cleric.Character.With(_w => { _w.Progression = cleric.Character.Progression.With(_w => { _w.ClassLevels = [9, 0, 0, 0, 0, 0, 0, 0]; }); });
        var actions = Actions(1, cleric, Creature(1, 8));

        Assert.Empty(actions.TurnUndead(cleric));
        Assert.True(actions.TurnOver);
    }

    // fxengine.pas:192-206 and combat.pas:330: a yell makes each able enemy want to kill the yeller, ends the turn, and is offered once.
    [Fact]
    public void AYellTauntsTheEnemiesAndEndsTheTurn()
    {
        var yeller = Creature(0, 5);
        yeller.Character = yeller.Character.With(_w => { _w.Identity = yeller.Character.Identity.With(_w => { _w.Race = Krynn.Core.Characters.Race.Kender; }); });
        var foe = Creature(1, 8);
        var actions = Actions(yeller, foe);

        Assert.Contains(9, actions.CommandChoices(yeller));
        var angry = actions.Yell(yeller);

        Assert.Same(foe, Assert.Single(angry));
        Assert.True(actions.TurnOver);
        Assert.DoesNotContain(9, actions.CommandChoices(yeller));
    }

    // charhlp.pas:1415-1426 and cbtacts.pas:1861-1864: a creature that wants to kill the yeller lists it first.
    [Fact]
    public void ATauntedCreatureListsTheYellerFirst()
    {
        var yeller = Creature(0, 12);
        var near = Creature(0, 6);
        var foe = Creature(1, 5);
        var creatures = new[] { yeller, near, foe };
        var arena = new CombatArena(Enumerable.Repeat((byte)5, CombatArena.Width * CombatArena.Height).ToArray());
        var finder = new TargetFinder(arena, creatures, new CombatRollsTests.Scripted([1]), new NoTargetVeto()) { YellTarget = () => yeller };
        foe.Character = foe.Character.With(_w => { _w.Effects = [new ModernGoldBox.Core.Characters.Effect(91, 0, 255, 0)]; });

        finder.CountTargets(foe, 255, false);

        Assert.Same(yeller, finder.TargetIndices[0]);
    }

    // cbtacts.pas:1415-1437 AimTargetMenu: the distance is the walk's doubled distance div 2, and Target is offered only within range.
    [Theory]
    [InlineData(6, 5, 1, true)]
    [InlineData(6, 6, 1, true)]
    [InlineData(7, 5, 2, false)]
    [InlineData(8, 5, 3, false)]
    public void TheAimDistanceIsInSquares(int x, int y, int squares, bool attackable)
    {
        var aimer = Creature(0, 5);
        var foe = Creature(1, x, y);
        var actions = Actions(aimer, foe);

        Assert.Equal(squares, actions.Distance(aimer, foe));
        Assert.Equal(attackable, actions.CanAimAt(aimer, foe));
    }

    // cbtacts.pas:1517-1620 ManualAimCursor: a creature in a clear line within range may be chosen, and the creature under the cursor is found.
    [Fact]
    public void TheCursorFindsACreatureWithinRange()
    {
        var aimer = Creature(0, 5);
        var foe = Creature(1, 8);
        var actions = Actions(aimer, foe);

        var cell = actions.CursorAt(aimer, 8, 5, 10, attackMode: true, emptyOk: false, creatureOk: true);

        Assert.True(cell.InLine);
        Assert.True(cell.TargetOk);
        Assert.Same(foe, cell.Target);
        Assert.Equal(3, cell.Distance);
    }

    // cbtacts.pas:1585-1606: out of range, the aimer itself in an attack, and open ground unless it is allowed are not valid cells.
    [Fact]
    public void TheCursorRefusesWhatTheAimCannotTake()
    {
        var aimer = Creature(0, 5);
        var foe = Creature(1, 8);
        var actions = Actions(aimer, foe);

        Assert.False(actions.CursorAt(aimer, 8, 5, 2, true, false, true).TargetOk);
        Assert.False(actions.CursorAt(aimer, 5, 5, 10, true, false, true).TargetOk);
        Assert.False(actions.CursorAt(aimer, 8, 5, 10, false, false, false).TargetOk);
        Assert.False(actions.CursorAt(aimer, 7, 7, 10, false, false, true).TargetOk);
        var ground = actions.CursorAt(aimer, 7, 7, 10, false, true, true);
        Assert.True(ground.TargetOk);
        Assert.Null(ground.Target);
    }

    // magic.pas:1028-1036: a caster takes its second pose as the spell goes out, which the screen shows (cbtmap.pas:446-463, frame 1).
    [Fact]
    public void ACasterTakesItsSecondPose()
    {
        var self = SpellWhere(row => row.CombatOk != 0 && (row.Targeting & 0x0F) == 0 && row.CastingTime < 3);
        var caster = Creature(0, 5);
        Memorize(caster, self);
        var actions = Actions(caster, Creature(1, 8));

        Assert.Empty(lastFight!.Posed);
        actions.Cast(caster, self, []);

        Assert.Same(caster, Assert.Single(lastFight.Posed));
    }
}
