using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;
using ModernGoldBox.Core.Magic;
using Xunit;

namespace DeathKnightsOfKrynn.Formats.Tests;

// Expectations come from combatai.pas (DKK): AiCanStep 261-304, AiMoveStep 311-382 and AiMoveAttack 389-482, with
// gdconsts.pas:134-142 (aiDirOffsets) and the terrain table (gdconsts.pas:1501, cost 1 for terrain 5, 255 for terrain 1).
public sealed class CombatAiMoveTests
{
    private const byte OpenGround = 5;
    private const byte Wall = 1;

    private static RoundCreature Creature(sbyte side = 1, byte stance = 2, byte movement = 24, byte npc = 0,
        CharacterClass characterClass = CharacterClass.Fighter, sbyte level = 3)
    {
        var character = CombatRollsTests.Character(saves: 10);
        return new(character.With(_w => {
            _w.Enabled = true;
            _w.Identity = character.Identity.With(_w => { _w.Npc = npc; _w.CharacterClass = characterClass; });
            _w.Progression = character.Progression.With(_w => { _w.HighestLevel = level; });
            _w.Combat = character.Combat.With(_w => { _w.Side = side; });
         }))
        {
            Initiative = 5,
            AiStance = stance,
            Movement = movement,
        };
    }

    private static CombatAi Ai(AiTestServices services, params int[] rolls) =>
        new(services, new CombatRollsTests.Scripted(rolls));

    private static AiTestServices Ground() => new();

    // Lines 275-278 and gdconsts.pas:134: the stance's pattern turns each attempt from the wanted direction.
    [Theory]
    [InlineData(1, 1, 3, 3)]   // stance 1 attempt 1: offset 8 -> 3
    [InlineData(2, 1, 3, 3)]   // stance 2 attempt 1: offset 8
    [InlineData(2, 2, 3, 4)]   // offset 1
    [InlineData(1, 3, 3, 1)]   // offset 6 -> 9 mod 8
    [InlineData(1, 4, 3, 4)]   // offset 1
    public void EachAttemptTurnsByThePatternOfTheStance(int stance, int attempt, int wanted, int expected)
    {
        var services = Ground();
        Ai(services).AiCanStep(Creature(stance: (byte)stance), attempt, wanted, out _);

        Assert.Equal(expected, Assert.Single(services.Probed));
    }

    // SOURCE DEFECT, combatai.pas:275: attempt 5 reads past the row: the next row's first byte, and for stance 6 the
    // byte declared after the table (4).
    [Theory]
    [InlineData(1, 2)]   // row 2, column 0: 2
    [InlineData(2, 6)]   // row 3, column 0: 6
    [InlineData(5, 4)]   // row 6, column 0: 4
    [InlineData(6, 4)]   // the tail byte
    public void TheFifthAttemptReadsOnIntoTheNextRow(int stance, int expectedOffset)
    {
        var services = Ground();
        Ai(services).AiCanStep(Creature(stance: (byte)stance), 5, 0, out _);

        Assert.Equal(expectedOffset, Assert.Single(services.Probed));
    }

    [Fact]
    public void LeavingTheArenaIsAnEdge()
    {
        var services = Ground();
        services.ProbeFunc = (_, _) => new AiProbe(0, 0, false, false);

        Assert.False(Ai(services).AiCanStep(Creature(), 1, 0, out var edge));
        Assert.True(edge);
    }

    [Fact]
    public void ImpassableGroundIsNotAnEdge()
    {
        var services = Ground();
        services.ProbeFunc = (_, _) => new AiProbe(0, Wall, false, false);

        Assert.False(Ai(services).AiCanStep(Creature(), 1, 0, out var edge));
        Assert.False(edge);
    }

    [Fact]
    public void ACellWithACreatureCannotBeEntered()
    {
        var services = Ground();
        services.ProbeFunc = (_, _) => new AiProbe(3, OpenGround, false, false);

        Assert.False(Ai(services).AiCanStep(Creature(), 1, 0, out _));
    }

    // Lines 285-290: a step costs twice the terrain, three times on a diagonal, and must be less than the movement left.
    [Theory]
    [InlineData(0, 3, true)]    // even direction: 2 < 3
    [InlineData(0, 2, false)]   // 2 is not less than 2
    [InlineData(1, 4, true)]    // diagonal: 3 < 4
    [InlineData(1, 3, false)]
    public void AStepCostsMoreOnADiagonal(int direction, int movement, bool expected)
    {
        var services = Ground();
        // Stance 1, attempt 1 turns by 8, which leaves the wanted direction as it is.
        Assert.Equal(expected, Ai(services).AiCanStep(Creature(stance: 1, movement: (byte)movement), 1, direction, out _));
    }

    // Lines 292-298: next to a stinking cloud it balks unless it is protected or saves.
    [Theory]
    [InlineData(false, false, false, false)]   // no protection, the save fails: balks
    [InlineData(true, false, false, true)]     // the save succeeds
    public void ACreatureBalksAtAStinkingCloudUnlessItSaves(bool save, bool globe, bool panicked, bool expected)
    {
        var services = Ground();
        services.SaveResult = save;
        services.ProbeFunc = (_, _) => new AiProbe(0, OpenGround, true, false);
        var creature = Creature(stance: 1);
        creature.Panicked = panicked;
        if (globe)
        {
            creature.Character = creature.Character.With(_w => { _w.Effects = [new Effect((byte)EffectKind.MinorGlobe, 5, 0, 0)]; });
        }

        Assert.Equal(expected, Ai(services).AiCanStep(creature, 1, 0, out _));
    }

    [Theory]
    [InlineData(EffectKind.MinorGlobe)]
    [InlineData(EffectKind.InvisibleByFlag)]
    [InlineData(EffectKind.StinkingCough)]
    [InlineData(EffectKind.ImmunePoisonHold)]
    public void ProtectionOrAPanicLetsItWalkIntoTheCloud(EffectKind kind)
    {
        var services = Ground();
        services.ProbeFunc = (_, _) => new AiProbe(0, OpenGround, true, false);
        var creature = Creature(stance: 1);
        creature.Character = creature.Character.With(_w => { _w.Effects = [new Effect((byte)kind, 5, 0, 0)]; });

        Assert.True(Ai(services).AiCanStep(creature, 1, 0, out _));
    }

    [Fact]
    public void APanickedCreatureIgnoresTheCloud()
    {
        var services = Ground();
        services.ProbeFunc = (_, _) => new AiProbe(0, OpenGround, true, false);
        var creature = Creature(stance: 1);
        creature.Panicked = true;

        Assert.True(Ai(services).AiCanStep(creature, 1, 0, out _));
    }

    // Lines 299-302: next to a cloudkill a creature below level 7 balks.
    [Theory]
    [InlineData(6, false)]
    [InlineData(7, true)]
    public void ALowLevelCreatureBalksAtACloudkill(int level, bool expected)
    {
        var services = Ground();
        services.ProbeFunc = (_, _) => new AiProbe(0, OpenGround, false, true);

        Assert.Equal(expected, Ai(services).AiCanStep(Creature(stance: 1, level: (sbyte)level), 1, 0, out _));
    }

    // Lines 325-326: a creature with no whole step left, or no initiative, only finishes its round.
    [Theory]
    [InlineData(1, 5)]
    [InlineData(24, 0)]
    public void ACreatureWithNothingLeftFinishesItsRound(int movement, int initiative)
    {
        var services = Ground();
        var creature = Creature(movement: (byte)movement);
        creature.Initiative = (sbyte)initiative;

        Ai(services).AiMoveStep(creature);

        Assert.DoesNotContain("move", services.Log);
        Assert.Equal(0, creature.Initiative);
    }

    // Line 327: a mage with no shield and nothing in slot 2 does not move unless it flees.
    [Fact]
    public void AMageWithNothingInSlotTwoStaysPut()
    {
        var services = Ground();
        var mage = Creature(characterClass: CharacterClass.Mage);

        Ai(services).AiMoveStep(mage);

        Assert.DoesNotContain("move", services.Log);
    }

    [Fact]
    public void AMageWithAShieldMoves()
    {
        var services = Ground();
        services.Slot2 = true;
        var mage = Creature(characterClass: CharacterClass.Mage);

        Ai(services).AiMoveStep(mage);

        Assert.Contains("move", services.Log);
    }

    // Lines 322-324: a non-player character of the party's side moves only while the hostiles are hurt enough.
    [Theory]
    [InlineData(50, 40, 10, true)]    // 50 <= 40 + 10
    [InlineData(51, 40, 10, false)]
    public void ANonPlayerPartyMemberMovesOnlyWhenTheHostilesAreHurt(int hostile, int morale, int roll, bool moves)
    {
        var services = Ground();
        services.HostileHpPercent = (byte)hostile;
        var ai = Ai(services, roll);
        ai.MoraleValue = (byte)morale;

        ai.AiMoveStep(Creature(side: 0, npc: 0x85));

        Assert.Equal(moves, services.Log.Contains("move"));
    }

    [Fact]
    public void AMonsterMovesWhateverItsMorale()
    {
        var services = Ground();
        Ai(services, 1).AiMoveStep(Creature(side: 1, npc: 0x85));

        Assert.Contains("move", services.Log);
    }

    // Lines 329-341: a step is taken in the direction the pattern gives, and remembered.
    [Fact]
    public void ACreatureStepsTowardItsTarget()
    {
        var services = Ground();
        services.Toward = 2;
        var ai = Ai(services);
        var creature = Creature(stance: 2);

        ai.AiMoveStep(creature);

        Assert.Equal(["prompt12", "key", "begin-step", "move", "terrain-after"], services.Log);
        Assert.Equal(2, services.StepDirections.Single());   // stance 2 attempt 1 turns by 8
        Assert.Equal(2, ai.LastMoveDirection);
    }

    // Lines 331-338: a fleeing creature picks stance 1 or 2 and heads away; the party's side goes the other way.
    // The direction is facing - ((facing + 2) mod 4) div 2 + 1, plus 4 for the party, mod 8.
    [Theory]
    [InlineData(0, 1, 0)]
    [InlineData(1, 1, 1)]
    [InlineData(2, 1, 3)]
    [InlineData(3, 1, 4)]
    [InlineData(2, 0, 7)]
    [InlineData(3, 0, 0)]
    public void AFleeingCreatureHeadsAway(int facing, int side, int expected)
    {
        var services = Ground();
        services.MapFacing = facing;
        var creature = Creature(side: (sbyte)side, stance: 4);
        creature.Fleeing = true;

        // The die for the stance gives 1; its first attempt turns by 8, which leaves the direction as it is.
        Ai(services, 1).AiMoveStep(creature);

        Assert.Equal(1, creature.AiStance);
        Assert.Equal(expected, services.Probed[0]);
    }

    // Lines 343-349: at the edge a fleeing creature tries to get away, and does.
    [Fact]
    public void AFleeingCreatureAtTheEdgeGetsAway()
    {
        var services = Ground();
        services.ProbeFunc = (_, _) => new AiProbe(0, 0, false, false);
        services.Flee.Enqueue(true);
        var creature = Creature();
        creature.Fleeing = true;

        Ai(services, 1).AiMoveStep(creature);

        Assert.False(creature.Fleeing);
        Assert.Equal(0, creature.Movement);
        Assert.Equal(0, creature.Initiative);
    }

    // Lines 350-366: five blocked attempts count as stuck: the stance changes, and the second time the target is dropped.
    [Fact]
    public void ABlockedCreatureIsStuck()
    {
        var services = Ground();
        services.ProbeFunc = (_, _) => new AiProbe(0, Wall, false, false);
        var ai = Ai(services);
        var creature = Creature(stance: 2);

        ai.AiMoveStep(creature);

        Assert.Equal(1, ai.StuckCount);
        Assert.Equal(3, creature.AiStance);   // stance mod 6 + 1
        Assert.DoesNotContain("move", services.Log);
        Assert.Equal(5, services.Probed.Count);
    }

    [Fact]
    public void AStuckCreatureDropsItsTargetAndLooksForAnother()
    {
        var services = Ground();
        services.ProbeFunc = (_, _) => new AiProbe(0, Wall, false, false);
        services.HasTarget = false;
        var ai = Ai(services);
        ai.StuckCount = 1;
        var creature = Creature();
        creature.Target = creature;

        ai.AiMoveStep(creature);

        Assert.Null(creature.Target);
        Assert.Contains("acquire", services.Log);
        Assert.Equal(0, creature.Initiative);   // no new target: it finishes the round
    }

    [Fact]
    public void ACreatureStuckThreeTimesGivesUpItsMove()
    {
        var services = Ground();
        services.ProbeFunc = (_, _) => new AiProbe(0, Wall, false, false);
        var ai = Ai(services);
        ai.StuckCount = 2;
        var creature = Creature();

        ai.AiMoveStep(creature);

        Assert.Equal(0, creature.Movement);
        Assert.DoesNotContain("move", services.Log);
    }

    // Lines 352-354: turning straight back is also stuck, though the step is still taken.
    [Fact]
    public void TurningBackOnItselfCountsAsStuck()
    {
        var services = Ground();
        services.Toward = 2;
        var ai = Ai(services);
        ai.LastMoveDirection = 6;   // (2 + 4) mod 8

        ai.AiMoveStep(Creature(stance: 2));

        Assert.Equal(1, ai.StuckCount);
        Assert.Contains("move", services.Log);
    }

    // Lines 369-381: a step that ends the creature (disabled) ends its actions, and one that leaves it helpless does too.
    [Fact]
    public void AHelplessCreatureEndsItsActionsAfterTheStep()
    {
        var services = Ground();
        services.Helpless = true;
        var creature = Creature();

        Ai(services).AiMoveStep(creature);

        Assert.Equal(0, creature.Initiative);
        Assert.Contains("terrain-after", services.Log);
    }

    // AiMoveAttack.
    [Fact]
    public void ACreatureWithNoInitiativeDoesNothing()
    {
        var services = Ground();
        var creature = Creature();
        creature.Initiative = 0;

        Assert.True(Ai(services).AiMoveAttack(creature));
        Assert.DoesNotContain("attack", services.Log);
        Assert.Contains("special", services.Log);
    }

    // Lines 405-406: a party member with someone to bandage spends the turn on it.
    [Fact]
    public void APartyMemberBandagesInsteadOfAttacking()
    {
        var services = Ground();
        services.BandageForAi = true;
        var creature = Creature(side: 0);

        Assert.True(Ai(services).AiMoveAttack(creature));
        Assert.Equal(0, creature.Initiative);
        Assert.DoesNotContain("attack", services.Log);
    }

    private static (RoundCreature Attacker, RoundCreature Target) Pair()
    {
        var attacker = Creature(side: 1);
        var target = Creature(side: 1);   // a target of the side the source accepts
        attacker.Target = target;
        return (attacker, target);
    }

    // Lines 432-446: a clear line within the weapon's range attacks the target at once.
    [Fact]
    public void ATargetInRangeIsAttacked()
    {
        var services = Ground();
        var (attacker, _) = Pair();

        Assert.True(Ai(services).AiMoveAttack(attacker));
        Assert.Equal(["special", "scroll", "note", "attack"], services.Log);
    }

    // Line 446: the line must be clear and the distance, in half cells, no more than twice the range.
    [Theory]
    [InlineData(true, 2, true)]
    [InlineData(true, 3, true)]    // 3 div 2 = 1
    [InlineData(true, 4, false)]
    [InlineData(false, 2, false)]
    public void TheLineMustBeClearAndShortEnough(bool clear, int distance, bool attacks)
    {
        var services = Ground();
        services.LineClear = clear;
        services.LineDistance = (ushort)distance;
        services.Range = 1;
        services.HasTarget = false;
        var (attacker, _) = Pair();

        Ai(services).AiMoveAttack(attacker);

        Assert.Equal(attacks, services.Log.Contains("attack"));
    }

    // Line 425-427: a weapon range of 0 or 255 counts as 1.
    [Theory]
    [InlineData(0)]
    [InlineData(255)]
    public void ARangeOfNoneOrAnyCountsAsOne(int range)
    {
        var services = Ground();
        services.Range = (byte)range;
        services.LineDistance = 4;   // 4 div 2 = 2 is beyond 1
        services.HasTarget = false;
        var (attacker, _) = Pair();

        Ai(services).AiMoveAttack(attacker);

        Assert.DoesNotContain("attack", services.Log);
    }

    // Line 432: a target of the party's side counts as no target, so a random one in range is picked.
    [Fact]
    public void ATargetOfThePartySideIsPassedOver()
    {
        var services = Ground();
        services.TargetCount = 1;
        var other = Creature(side: 0);
        services.Targets.Add(other);
        var attacker = Creature(side: 1);
        attacker.Target = other;

        Ai(services, 1).AiMoveAttack(attacker);

        Assert.Contains("attack", services.Log);
        Assert.Equal(["special", "scroll", "note", "attack"], services.Log);
    }

    // Lines 441-452: nobody in range: a creature that finds a target steps toward it.
    [Fact]
    public void WithNobodyInRangeItMovesToward()
    {
        var services = Ground();
        services.LineClear = false;
        services.TargetCount = 0;
        var (attacker, _) = Pair();
        // The step leaves the creature with no initiative, which ends the turn.
        services.Attack = (_, _, _) => true;

        Ai(services).AiMoveAttack(attacker);

        Assert.Contains("prompt12", services.Log);
    }

    [Fact]
    public void WithNoTargetAtAllItFinishesTheRound()
    {
        var services = Ground();
        services.LineClear = false;
        services.TargetCount = 0;
        services.HasTarget = false;
        var (attacker, _) = Pair();

        // EndActions sets done but leaves canAct, so the source returns False; the caller's loop finishes the round.
        Assert.False(Ai(services).AiMoveAttack(attacker));
        Assert.Equal(0, attacker.Initiative);
    }

    // Lines 454-461: a ranged weapon with an enemy beside it is swapped for a melee one, which ends the pass.
    [Fact]
    public void ARangedFighterWithAnEnemyBesideItRearms()
    {
        var services = Ground();
        services.LineClear = false;
        services.TargetCount = 1;
        services.Targets.Add(Creature(side: 0));
        services.Ranged = true;
        var attacker = Creature(side: 1);

        Ai(services, 1).AiMoveAttack(attacker);

        Assert.Contains("equip", services.Log);
        Assert.DoesNotContain("attack-ranged", services.Log);
    }

    // Lines 462-476: a sweep attack ends the actions; the attack that ends the turn does too.
    [Fact]
    public void ASweepAttackEndsTheActions()
    {
        var services = Ground();
        services.Swept = true;
        var (attacker, _) = Pair();

        // EndActions makes the loop's condition false but canAct stays true: the source returns False here.
        Assert.False(Ai(services).AiMoveAttack(attacker));
        Assert.Equal(0, attacker.Initiative);
        Assert.DoesNotContain("attack", services.Log);
    }

    [Fact]
    public void ARangedAttackCarriesTheRangedWeapon()
    {
        var services = Ground();
        services.Ranged = true;
        services.FoundRanged = true;
        var (attacker, _) = Pair();

        Ai(services).AiMoveAttack(attacker);

        Assert.Contains("attack-ranged", services.Log);
    }

    // Lines 470-472: a throwing weapon at point-blank range is not thrown.
    [Fact]
    public void AThrowingWeaponAtPointBlankIsNotThrown()
    {
        var services = Ground();
        services.Ranged = true;
        services.FoundRanged = true;
        services.Throwable = true;
        services.DistanceBetween = 1;
        var (attacker, _) = Pair();

        Ai(services).AiMoveAttack(attacker);

        Assert.Contains("attack", services.Log);
        Assert.DoesNotContain("attack-ranged", services.Log);
    }

    // Lines 476-477: a target that falls ends the pass, and the next pass looks for another.
    [Fact]
    public void AFallenTargetEndsThePass()
    {
        var services = Ground();
        var (attacker, target) = Pair();
        services.Attack = (_, t, _) => { t.Character = t.Character.With(_w => { _w.Enabled = false; }); return false; };

        // The turn is not over: the source returns canAct = False, which is False here.
        Assert.False(Ai(services).AiMoveAttack(attacker));
        Assert.Equal(1, services.Log.Count(l => l == "attack"));
        Assert.False(target.Character.Enabled);
    }

    // Lines 417-420: at most 21 passes; the 21st finishes the round, but still attacks.
    [Fact]
    public void ThePassesAreLimitedToTwenty()
    {
        var services = Ground();
        services.Attack = (_, _, _) => false;
        var (attacker, _) = Pair();

        Assert.True(Ai(services).AiMoveAttack(attacker));
        Assert.Equal(21, services.Log.Count(l => l == "attack"));
        Assert.Equal(0, attacker.Initiative);
    }

    // Lines 408-412: a fleeing creature spends its movement first.
    [Fact]
    public void AFleeingCreatureSpendsItsMovementFirst()
    {
        var services = Ground();
        var (attacker, _) = Pair();
        attacker.Fleeing = true;
        attacker.Movement = 2;
        services.Targetable = true;

        Ai(services, 1).AiMoveAttack(attacker);

        Assert.Contains("prompt1", services.Log);
    }
}
