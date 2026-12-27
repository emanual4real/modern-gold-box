using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;
using ModernGoldBox.Core;
using Xunit;

namespace DeathKnightsOfKrynn.Formats.Tests;

// Expectations come from combatai.pas (DKK): CombatAiControl 41-82, TurnUndeadAi 87-99, SelectItemToUse 104-141,
// SelectSpellToCast 224-249, FinishRound 487-493 and CheckMorale 542-575; charhlp.pas:1446-1462 (EndActions, Guard).
public sealed class CombatAiTests
{
    private static RoundCreature Creature(
        byte npc = 0,
        sbyte side = 1,
        byte hitPoints = 10,
        byte maximum = 10,
        byte intelligence = 10,
        sbyte[]? levels = null)
    {
        var character = CombatRollsTests.Character(saves: 10);
        var abilities = character.Abilities.ToArray();
        abilities[1] = new(intelligence, intelligence);
        return new(character.With(_w => {
            _w.Enabled = true;
            _w.Abilities = abilities;
            _w.Identity = character.Identity.With(_w => { _w.Npc = npc; });
            _w.HitPoints = character.HitPoints.With(_w => { _w.Current = hitPoints; _w.Maximum = maximum; });
            _w.Progression = character.Progression.With(_w => { _w.ClassLevels = levels ?? [0, 0, 0, 0, 0, 0, 0, 0]; });
            _w.Combat = character.Combat.With(_w => { _w.Side = side; });
            _w.Spells = character.Spells;
         }))
        {
            Initiative = 5,
            CanCast = true,
            Target = null,
        };
    }

    private static CombatAi Ai(AiTestServices services, params int[] rolls) =>
        new(services, new CombatRollsTests.Scripted(rolls));

    [Fact]
    public void EndingTheActionsClearsTheTurn()
    {
        var creature = Creature();
        creature.SpellCast = 3;
        creature.Guarding = true;
        creature.Movement = 8;

        Assert.True(CombatAi.EndActions(creature));
        Assert.Equal(0, creature.Initiative);
        Assert.Equal(0, creature.SpellCast);
        Assert.False(creature.Guarding);
        Assert.Equal(0, creature.Movement);
    }

    // charhlp.pas:1455-1462: a panicked creature does not guard.
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void GuardingNeedsNoPanic(bool panicked, bool guards)
    {
        var services = new AiTestServices();
        var creature = Creature();
        creature.Panicked = panicked;

        Assert.True(CombatAi.Guard(creature, services));
        Assert.Equal(guards, creature.Guarding);
        Assert.Equal(guards, services.Log.Contains("guarding"));
        Assert.Equal(0, creature.Initiative);
    }

    // Lines 502-503 and 510-514: the die only decides when the stance is 1..4; 8 gives 5 or 6.
    [Theory]
    [InlineData(new[] { 8, 2 }, 0, 6)]      // stance 0: roll 1d8 = 8, then 1d2 = 2 -> 6
    [InlineData(new[] { 3, 4 }, 0, 4)]      // 1d8 = 3, then 1d4 = 4
    [InlineData(new[] { 1, 8, 1 }, 2, 5)]   // stance 2, 1d4 = 1 rerolls: 1d8 = 8, 1d2 = 1 -> 5
    public void TheStanceIsRerolledWhenOutsideOneToFourOrOnAOne(int[] rolls, int stance, int expected)
    {
        var services = new AiTestServices { Keystroke = true };
        var creature = Creature();
        creature.AiStance = (byte)stance;

        Ai(services, rolls).Control(creature);

        Assert.Equal(expected, creature.AiStance);
    }

    [Fact]
    public void AStanceOfOneToFourIsKeptUnlessTheDieIsAOne()
    {
        var services = new AiTestServices { Keystroke = true };
        var creature = Creature();
        creature.AiStance = 3;

        Ai(services, 4).Control(creature);

        Assert.Equal(3, creature.AiStance);
    }

    [Fact]
    public void ATurnWithNoTargetLooksForOneAndAKeystrokeEndsIt()
    {
        var services = new AiTestServices { Keystroke = true, HasTarget = false };
        var creature = Creature();
        creature.AiStance = 2;

        Ai(services, 4).Control(creature);

        Assert.Equal(["acquire", "key", "clear"], services.Log.Take(3));
        Assert.Equal(5, creature.Initiative); // CheckKeystroke's result is `done`, so the turn does nothing more.
    }

    [Fact]
    public void ADisabledCreatureEndsItsActions()
    {
        var services = new AiTestServices();
        var creature = Creature();
        creature.Character = creature.Character.With(_w => { _w.Enabled = false; });
        creature.AiStance = 2;

        Ai(services, 4).Control(creature);

        Assert.Equal(0, creature.Initiative);
        Assert.DoesNotContain("equip", services.Log);
    }

    // Lines 66-79: with nothing else to do the creature readies itself and moves and attacks until the turn ends.
    [Fact]
    public void ATurnWithNothingElseMovesAndAttacks()
    {
        var services = new AiTestServices { MoveAttackTurns = 2 };
        var creature = Creature();
        creature.AiStance = 2;
        creature.Target = creature;

        Ai(services, 4, 20, 1, 1).Control(creature);

        Assert.Equal(2, services.Log.Count(l => l == "move-attack"));
        Assert.Contains("equip", services.Log);
    }

    // Lines 75-77: without a target the creature finishes its round: it guards.
    [Fact]
    public void ACreatureWithNoTargetGuards()
    {
        var services = new AiTestServices { HasTarget = false };
        var creature = Creature();
        creature.AiStance = 2;
        creature.Target = creature;

        Ai(services, 4, 20, 1, 1).Control(creature);

        Assert.True(creature.Guarding);
        Assert.DoesNotContain("move-attack", services.Log);
    }

    // Lines 66-69: a spell begun in an earlier round is carried on, ahead of turning undead and new spells.
    [Fact]
    public void ASpellBegunEarlierIsCast()
    {
        var services = new AiTestServices { TurnUndeadTarget = true, UndeadCount = 5 };
        var creature = Creature(levels: [5, 0, 0, 0, 0, 0, 0, 0]);
        creature.AiStance = 2;
        creature.SpellCast = 7;

        Ai(services, 4, 20, 1, 1).Control(creature);

        Assert.Contains("cast-begun", services.Log);
        Assert.DoesNotContain("turn-undead", services.Log);
        Assert.Contains("acquire-drop", services.Log);
        Assert.Equal(0, creature.Initiative);
    }

    // Lines 87-99.
    [Theory]
    [InlineData(5, 1, 0, true)]     // a cleric with turns left and a target
    [InlineData(5, 0, 3, true)]     // a paladin above level 2
    [InlineData(5, 0, 2, false)]    // level 2 is not enough
    [InlineData(0, 1, 0, false)]    // no undead
    public void OnlyAClericOrAHighPaladinTurnsUndead(int undead, int cleric, int paladin, bool expected)
    {
        var services = new AiTestServices { UndeadCount = undead, TurnUndeadTarget = true };
        var creature = Creature(levels: [(sbyte)cleric, 0, 0, (sbyte)paladin, 0, 0, 0, 0]);

        Assert.Equal(expected, Ai(services).TurnUndeadAi(creature));
        Assert.Equal(expected, services.Log.Contains("turn-undead"));
    }

    [Fact]
    public void ACreatureThatHasUsedItsTurnsDoesNotTurnUndead()
    {
        var services = new AiTestServices { UndeadCount = 2, TurnUndeadTarget = true };
        var creature = Creature(levels: [5, 0, 0, 0, 0, 0, 0, 0]);
        creature.TurnAttempts = 2;

        Assert.False(Ai(services).TurnUndeadAi(creature));
    }

    // DECIDED (user, 2026-12-24, CB-8a): CoK's SelectItemToUse (combatai.pas:193-243): a d7 of passes over the equipped items that are
    // not readable, each pass asking one less priority.
    [Fact]
    public void AnItemTheSpellTestAcceptsIsUsed()
    {
        var services = new AiTestServices { ItemSpellAccepted = (_, priority) => priority <= 6 };
        var creature = Holding(effect: 15);

        Assert.True(new CombatAi(services, new CombatRollsTests.Scripted([3])).SelectItemToUse(creature));

        Assert.Equal([((byte)15, (byte)7), ((byte)15, (byte)6)], services.ItemSpellsAsked);
        Assert.Equal(0, services.UsedItem);
    }

    // SOURCE DEFECT: combatai.pas:236-240 judges an effect above 56 as the spell 23 lower.
    [Fact]
    public void AnEffectAboveFiftySixIsJudgedAsTheSpellTwentyThreeLower()
    {
        var services = new AiTestServices();

        Assert.False(new CombatAi(services, new CombatRollsTests.Scripted([1])).SelectItemToUse(Holding(effect: 70)));

        Assert.Equal([((byte)47, (byte)7)], services.ItemSpellsAsked);
    }

    [Theory]
    [InlineData(false, 1, false)]
    [InlineData(true, 0, false)]
    [InlineData(true, 1, true)]
    public void NoItemIsUsedWithoutThePermissionOrAnEnemyOrUnderAntiMagic(bool canUse, int enemies, bool antiMagic)
    {
        var services = new AiTestServices { ItemSpellAccepted = (_, _) => true, EnemyCount = enemies, AntiMagic = antiMagic };
        var creature = Holding(effect: 15);
        creature.CanUseItem = canUse;

        Assert.False(new CombatAi(services, new CombatRollsTests.Scripted([1])).SelectItemToUse(creature));
        Assert.Null(services.UsedItem);
    }

    private static RoundCreature Holding(byte effect)
    {
        var creature = Creature();
        creature.Character = creature.Character.With(_w => {
            _w.Items = [new DeathKnightsOfKrynn.Core.Characters.Item("Wand", 10, [0, 0, 0], 0, 0, true, 0, false, 0, 0, 0, 2, effect, 0, null)];
        });
        creature.CanUseItem = true;
        return creature;
    }

    [Theory]
    [InlineData(true, false, true, 0xFF, false)]   // antimagic
    [InlineData(false, false, true, 0, false)]     // a monster with magic off
    [InlineData(false, true, true, 0, true)]       // magic on
    [InlineData(false, false, true, 0x80, true)]   // npc 0x80 and over casts regardless
    public void ACreatureCastsOnlyWhenMagicAllowsIt(bool antiMagic, bool magicOn, bool canCast, int npc, bool asks)
    {
        var services = new AiTestServices { AntiMagic = antiMagic, MagicOn = magicOn, Spell = 4, AiPriority = 5 };
        var creature = Creature(npc: (byte)(npc == 0xFF ? 0 : npc));
        creature.CanCast = canCast;

        Ai(services, 100, 1).SelectSpellToCast(creature);

        Assert.Equal(asks, services.Log.Contains("cast"));
    }

    // Lines 240-246: a fighter-type's levels, times 4, are the roll to beat; the spell's priority must reach a 1d5.
    [Theory]
    [InlineData(5, 21, 3, 4, true)]    // fighter 5: score 20; 1d100 = 21 beats it; priority 4 >= 3
    [InlineData(5, 21, 3, 3, true)]
    [InlineData(5, 21, 4, 3, false)]   // priority 3 < 4
    public void TheCasterMustBeatItsFightingScoreAndThePriority(int fighter, int roll, int priorityRoll, int priority, bool cast)
    {
        var services = new AiTestServices { MagicOn = true, Spell = 4, AiPriority = (byte)priority };
        var creature = Creature(levels: [0, 0, (sbyte)fighter, 0, 0, 0, 0, 0]);

        var outcome = Ai(services, roll, priorityRoll).SelectSpellToCast(creature);

        Assert.Equal(cast, outcome);
    }

    [Fact]
    public void ARollEqualToTheScoreDoesNotCast()
    {
        var services = new AiTestServices { MagicOn = true, Spell = 4, AiPriority = 5 };
        var creature = Creature(levels: [0, 0, 5, 0, 0, 0, 0, 0]);

        Assert.False(Ai(services, 20, 1).SelectSpellToCast(creature));
        Assert.DoesNotContain("cast", services.Log);
    }

    // Lines 487-493.
    [Theory]
    [InlineData(true, false, 5, false)]
    [InlineData(false, true, 5, false)]
    [InlineData(false, false, 0, false)]
    [InlineData(false, false, 5, true)]
    public void AHelplessOrRangedOrSpentCreatureJustEndsItsActions(bool helpless, bool ranged, int initiative, bool guards)
    {
        var services = new AiTestServices { Helpless = helpless, Ranged = ranged };
        var creature = Creature();
        creature.Initiative = (sbyte)initiative;

        Assert.True(Ai(services).FinishRound(creature));
        Assert.Equal(guards, creature.Guarding);
    }

    // Lines 546-574: party members never check, a panicked creature flees and a monster checks its morale.
    [Fact]
    public void APartyMemberNeverChecksMorale()
    {
        var services = new AiTestServices();
        var creature = Creature(npc: 0, side: 0);

        Assert.False(Ai(services).CheckMorale(creature));
        Assert.False(creature.Fleeing);
        Assert.Contains("remove-ai", services.Log);
    }

    [Fact]
    public void APanickedCreatureIsForcedToFlee()
    {
        var services = new AiTestServices();
        var creature = Creature();
        creature.Panicked = true;

        Assert.False(Ai(services).CheckMorale(creature));
        Assert.True(creature.Fleeing);
        Assert.Contains("forced", services.Log);
    }

    // Lines 553-558: morale is twice the low 7 bits of npc, and 0 above 102. Healthy hostiles (100%) hold a monster
    // whose own morale broke, because they are above 100 less the zone's base.
    [Theory]
    [InlineData(0x80 + 60, 10, 10)]   // morale 120 is above 102, so 0: its own check fails, the hostiles hold
    [InlineData(0x80 + 40, 10, 10)]   // morale 80 against 0% lost: holds
    [InlineData(0x80 + 40, 1, 10)]    // morale 80 against 90% lost: breaks, the hostiles hold
    public void AMonsterWithHealthyHostilesKeepsFighting(int npc, int hitPoints, int maximum)
    {
        var services = new AiTestServices { HostileHpPercent = 100, MoraleBase = 50, EnemyMovement = 99 };
        var creature = Creature(npc: (byte)npc, hitPoints: (byte)hitPoints, maximum: (byte)maximum);

        Assert.False(Ai(services).CheckMorale(creature));
        Assert.False(creature.Fleeing);
    }

    // Lines 559-571: a failed check flees from a creature at least twice as fast as the fastest enemy, else surrenders.
    [Fact]
    public void ABrokenCreatureFleesWhenItIsMuchFaster()
    {
        var services = new AiTestServices { HostileHpPercent = 10, MoraleBase = 50, EnemyMovement = 6, Movement = 24 };
        var creature = Creature(npc: 0x80 + 5, hitPoints: 2, maximum: 10);

        Assert.False(Ai(services).CheckMorale(creature));
        Assert.True(creature.Fleeing);
    }

    [Fact]
    public void ABrokenCreatureSurrendersWhenItIsClever()
    {
        var services = new AiTestServices { HostileHpPercent = 10, MoraleBase = 50, EnemyMovement = 20, Movement = 24 };
        var creature = Creature(npc: 0x80 + 5, hitPoints: 2, maximum: 10, intelligence: 6);

        Assert.True(Ai(services).CheckMorale(creature));
        Assert.Equal(CreatureStatus.Unconscious, creature.Character.Status);
        Assert.Equal(0, creature.Initiative);
    }

    [Fact]
    public void ABrokenCreatureOfLowWitsFightsOn()
    {
        var services = new AiTestServices { HostileHpPercent = 10, MoraleBase = 50, EnemyMovement = 20, Movement = 24 };
        var creature = Creature(npc: 0x80 + 5, hitPoints: 2, maximum: 10, intelligence: 5);

        Assert.False(Ai(services).CheckMorale(creature));
        Assert.False(creature.Fleeing);
    }

    // Line 564: a party-side non-player character with failed morale is always tested for fleeing.
    [Fact]
    public void ANonPlayerPartyMemberBreaksWithTheHostilesWhoseHealthIsHigh()
    {
        var services = new AiTestServices { HostileHpPercent = 100, MoraleBase = 50, EnemyMovement = 6, Movement = 24 };
        var creature = Creature(npc: 0x80 + 5, side: 0, hitPoints: 2, maximum: 10);

        Assert.False(Ai(services).CheckMorale(creature));
        Assert.True(creature.Fleeing);
    }
}
