using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CombatAiPolicyTests
{
    [Fact]
    public void ConditionFourteenUsesPortedConeCollector()
    {
        var actor = CreateCombatant(
            1,
            new(10, 10),
            CombatSide.Enemy);
        var onCenterRay = CreateCombatant(
            2,
            new(12, 10),
            CombatSide.Player);
        var outsideCone = CreateCombatant(
            3,
            new(10, 20),
            CombatSide.Player);
        actor.Character.AddEffect(new(new(EffectKind.ResistColdElectricity), 0, 3, 0));
        var session = CreateSession(actor, onCenterRay, outsideCone);

        var decision = new CombatAiPolicy(
            new FixedRandom(1))
            .Decide(session, actor, 100);

        Assert.Equal(CombatAiIntent.Done, decision.Intent);
        Assert.False(onCenterRay.IsInPlay);
        Assert.True(outsideCone.IsInPlay);
    }

    [Fact]
    public void SelectsMeleeAgainstNearestAdjacentEnemy()
    {
        var actor = CreateCombatant(1, new(1, 1), CombatSide.Player);
        var near = CreateCombatant(2, new(2, 1), CombatSide.Enemy);
        var far = CreateCombatant(3, new(5, 5), CombatSide.Enemy);
        var session = CreateSession(actor, near, far);

        var decision = new CombatAiPolicy(
            new FixedRandom(1)).Decide(
            session,
            actor,
            hostileHitPointPercent: 100);

        Assert.Equal(CombatAiIntent.MeleeAttack, decision.Intent);
        Assert.Equal(near.Character.Identity.Id, decision.Target);
    }

    [Fact]
    public void FleeingStateOverridesNormalIntent()
    {
        // combatai.pas:499-503: AiMoveAttack burns a fleeing creature's
        // movement before it would attack an adjacent enemy.
        var actor = CreateCombatant(1, new(1, 1), CombatSide.Player);
        var enemy = CreateCombatant(2, new(2, 1), CombatSide.Enemy);
        var session = CreateSession(actor, enemy);
        actor.Fleeing = true;

        var decision = new CombatAiPolicy(
            new FixedRandom(1)).Decide(session, actor, 100);

        Assert.Equal(CombatAiIntent.Flee, decision.Intent);
    }

    [Fact]
    public void FleeingCreatureWithoutTargetFinishesInsteadOfFleeing()
    {
        // combatai.pas:107-111: AiMoveAttack (and its flee steps) runs only
        // when AcquireTarget succeeds; otherwise FinishRound.
        var actor = CreateCombatant(1, new(1, 1), CombatSide.Player);
        var session = CreateSession(actor);
        actor.Fleeing = true;

        var decision = new CombatAiPolicy().Decide(session, actor, 100);

        Assert.Equal(CombatAiIntent.Done, decision.Intent);
    }

    [Fact]
    public void FleeingCreatureStillCastsAvailableSpell()
    {
        // combatai.pas:87-102: CheckMorale's flee flag does not stop
        // SelectSpellToCast, which comes before the move/attack loop.
        var actor = CreateCombatant(1, new(1, 1), CombatSide.Player);
        actor.CanCast = true;
        var enemy = CreateCombatant(2, new(3, 1), CombatSide.Enemy);
        var session = CreateSession(actor, enemy);
        actor.Fleeing = true;

        var decision = new CombatAiPolicy().Decide(
            session,
            actor,
            100,
            availableSpell: new(SpellKind.MagicMissile));

        Assert.Equal(CombatAiIntent.CastSpell, decision.Intent);
        Assert.Equal(new SpellId(SpellKind.MagicMissile), decision.Spell);
    }

    [Fact]
    public void FleeingClericStillTurnsUndead()
    {
        // combatai.pas:87-99: TurnUndeadAi is tried before the move/attack
        // loop whatever CheckMorale decided.
        var actor = CreateCombatant(1, new(1, 1), CombatSide.Player);
        actor.Character.Progression.SetClassLevel(
            (int)CharacterClass.Cleric,
            1);
        var undead = CreateCombatant(2, new(2, 1), CombatSide.Enemy);
        undead.UndeadLevel = 1;
        var session = CreateSession(actor, undead);
        actor.Fleeing = true;

        var decision = new CombatAiPolicy().Decide(
            session,
            actor,
            100,
            canTurnUndead: true);

        Assert.Equal(CombatAiIntent.TurnUndead, decision.Intent);
        Assert.Equal(undead.Character.Identity.Id, decision.Target);
    }

    [Fact]
    public void UnarmoredMagicUserGuardsInsteadOfAdvancing()
    {
        var actor = CreateCombatant(
            1,
            new(1, 1),
            CombatSide.Player,
            CharacterClass.Mage);
        var target = CreateCombatant(
            2,
            new(5, 5),
            CombatSide.Enemy);
        var session = CreateSession(actor, target);

        var decision = new CombatAiPolicy(
            new FixedRandom(2)).Decide(
            session,
            actor,
            100);

        Assert.Equal(CombatAiIntent.Guard, decision.Intent);
    }

    [Fact]
    public void NonPlayerPartyCharacterCanFailAdvanceMoraleRoll()
    {
        var actor = CreateCombatant(
            1,
            new(1, 1),
            CombatSide.Player);
        actor.Character.Identity.SetNpc(0xb3);
        actor.Character.AddEffect(new(new(EffectKind.Curse), 0, 1, 0));
        var target = CreateCombatant(
            2,
            new(5, 5),
            CombatSide.Enemy);
        var session = CreateSession(actor, target);

        var decision = new CombatAiPolicy(
            new FixedRandom(2)).Decide(
            session,
            actor,
            hostileHitPointPercent: 100);

        Assert.Equal(CombatAiIntent.Guard, decision.Intent);
    }

    [Fact]
    public void HelplessCreatureDoesNothing()
    {
        var actor = CreateCombatant(1, new(1, 1), CombatSide.Player);
        actor.Character.AddEffect(new(KnownEffectIds.Helpless, 0, 1, 0));
        var session = CreateSession(actor);

        var decision = new CombatAiPolicy().Decide(session, actor, 100);

        Assert.Equal(CombatAiIntent.Done, decision.Intent);
    }

    [Fact]
    public void CastIntentUsesAvailableSpell()
    {
        var actor = CreateCombatant(1, new(1, 1), CombatSide.Player);
        actor.CanCast = true;
        var enemy = CreateCombatant(2, new(3, 1), CombatSide.Enemy);
        var session = CreateSession(actor, enemy);

        var decision = new CombatAiPolicy().Decide(
            session,
            actor,
            100,
            availableSpell: new(SpellKind.MagicMissile));

        Assert.Equal(CombatAiIntent.CastSpell, decision.Intent);
        Assert.Equal(new SpellId(SpellKind.MagicMissile), decision.Spell);
    }

    [Fact]
    public void NpcSelectsMemorizedSpellThroughSourcePriorityBands()
    {
        var actor = CreateCombatant(
            1,
            new(1, 1),
            CombatSide.Enemy);
        actor.Character.Identity.SetNpc(0xb3);
        actor.Character.Spells.SetMemorized(1, new(SpellKind.ProtectionFromEvil));
        actor.CanCast = true;
        var target = CreateCombatant(
            2,
            new(3, 1),
            CombatSide.Player);
        var session = CreateSession(actor, target);

        var decision = new CombatAiPolicy(
            new FixedRandom(7))
            .Decide(session, actor, 100);

        Assert.Equal(CombatAiIntent.CastSpell, decision.Intent);
        Assert.Equal(new SpellId(SpellKind.ProtectionFromEvil), decision.Spell);
    }

    [Fact]
    public void NpcDoesNotSelectMemorizedSpellWithoutCombatProfile()
    {
        var (session, actor) = CreateLoneCaster(new(SpellKind.ProtectionFromEvil));

        var decision = new CombatAiPolicy(
            new FixedRandom(7))
            .Decide(
                session,
                actor,
                100,
                hasCombatProfile: _ => false);

        // The setup of NpcSelectsMemorizedSpellThroughSourcePriorityBands,
        // where the source casts spell 6 (combatai.pas:283-287). Without a
        // profile the port turns it down and the creature acts without it.
        Assert.NotEqual(CombatAiIntent.CastSpell, decision.Intent);
        Assert.Null(decision.Spell);
    }

    [Fact]
    public void SpellWithoutCombatProfileUsesTheSourceDrawsOfADeclinedPick()
    {
        // combatai.pas:275-291 SelectSpellToCast draws 1d7 bands, then
        // three 1d(spellCount) picks per band, each checked by
        // DecideCastSpell (line 286). Spell 5 has AiPriority 0, below every
        // band's minimum priority (7 down to 1), so the source declines
        // every pick. Spell 6 without a profile must be declined in the
        // same way, with the same draws.
        var unprofiledRandom = new CountingRandom(7);
        var (unprofiledSession, unprofiledActor) =
            CreateLoneCaster(new(SpellKind.ProtectionFromEvil));
        var unprofiled = new CombatAiPolicy(unprofiledRandom)
            .Decide(
                unprofiledSession,
                unprofiledActor,
                100,
                hasCombatProfile: _ => false);
        var declinedRandom = new CountingRandom(7);
        var (declinedSession, declinedActor) =
            CreateLoneCaster(new(SpellKind.DetectMagicCleric));
        var declined = new CombatAiPolicy(declinedRandom)
            .Decide(
                declinedSession,
                declinedActor,
                100,
                hasCombatProfile: _ => true);

        Assert.Equal(declined.Intent, unprofiled.Intent);
        Assert.Null(unprofiled.Spell);
        Assert.Null(declined.Spell);
        Assert.Equal(declinedRandom.Draws, unprofiledRandom.Draws);
    }

    [Fact]
    public void TurnUndeadRequiresClericLevels()
    {
        var actor = CreateCombatant(1, new(1, 1), CombatSide.Player);
        var undead = CreateCombatant(2, new(2, 1), CombatSide.Enemy);
        undead.UndeadLevel = 1;
        var session = CreateSession(actor, undead);

        var decision = new CombatAiPolicy().Decide(
            session,
            actor,
            100,
            canTurnUndead: true);

        Assert.NotEqual(CombatAiIntent.TurnUndead, decision.Intent);
    }

    [Fact]
    public void TurnUndeadRequiresUsesRemainingAgainstPresentUndead()
    {
        var actor = CreateCombatant(1, new(1, 1), CombatSide.Player);
        actor.Character.Progression.SetClassLevel(0, 1);
        var undead = CreateCombatant(2, new(2, 1), CombatSide.Enemy);
        undead.UndeadLevel = 1;
        var session = CreateSession(actor, undead);
        actor.TurnUses = 1;

        var decision = new CombatAiPolicy().Decide(
            session,
            actor,
            100,
            canTurnUndead: true);

        Assert.NotEqual(CombatAiIntent.TurnUndead, decision.Intent);
    }

    [Fact]
    public void ActiveEarlierClericLevelsAllowTurnUndeadIntent()
    {
        var actor = CreateCombatant(1, new(1, 1), CombatSide.Player);
        actor.Character.Progression.SetClassLevel((int)CharacterClass.Fighter, 5);
        actor.Character.Progression.SetEarlierClassLevel(
            (int)CharacterClass.Cleric,
            3);
        actor.Character.Progression.DualClassThreshold = 2;
        var undead = CreateCombatant(2, new(2, 1), CombatSide.Enemy);
        undead.UndeadLevel = 1;
        var session = CreateSession(actor, undead);

        var decision = new CombatAiPolicy().Decide(
            session,
            actor,
            100,
            canTurnUndead: true);

        Assert.Equal(CombatAiIntent.TurnUndead, decision.Intent);
    }

    [Fact]
    public void TurnUndeadIntentTargetsHighestLevelUndeadInsteadOfNearestEnemy()
    {
        var actor = CreateCombatant(1, new(1, 1), CombatSide.Player);
        actor.Character.Progression.SetClassLevel((int)CharacterClass.Cleric, 1);
        var nearest = CreateCombatant(2, new(2, 1), CombatSide.Enemy);
        var lowUndead = CreateCombatant(3, new(5, 5), CombatSide.Enemy);
        lowUndead.UndeadLevel = 1;
        var highUndead = CreateCombatant(4, new(6, 6), CombatSide.Enemy);
        highUndead.UndeadLevel = 2;
        var session = CreateSession(actor, nearest, lowUndead, highUndead);

        var decision = new CombatAiPolicy().Decide(
            session,
            actor,
            100,
            canTurnUndead: true);

        Assert.Equal(CombatAiIntent.TurnUndead, decision.Intent);
        Assert.Equal(highUndead.Character.Identity.Id, decision.Target);
    }

    private static CombatSession CreateSession(params CombatantState[] combatants)
    {
        var session = new CombatSession(combatants, new FixedRandom(1));
        session.Start();
        session.BeginRound();
        return session;
    }

    private static CombatantState CreateCombatant(
        int id,
        CombatPosition position,
        CombatSide side,
        CharacterClass characterClass = CharacterClass.Fighter) =>
        new(
            new Character(
                new CharacterIdentity(
                    new(id),
                    $"Combatant {id}",
                    Race.Human,
                    characterClass,
                    0,
                    0),
                new(),
                new())
            {
                CurrentHitPoints = 10,
                MaximumHitPoints = 10,
                Progression = new() { MovementBase = 12 },
            },
            side,
            position,
            side == CombatSide.Player);

    // An NPC enemy caster with one memorized spell and an enemy two cells
    // away, as in NpcSelectsMemorizedSpellThroughSourcePriorityBands.
    private static (CombatSession Session, CombatantState Actor)
        CreateLoneCaster(SpellId spell)
    {
        var actor = CreateCombatant(
            1,
            new(1, 1),
            CombatSide.Enemy);
        actor.Character.Identity.SetNpc(0xb3);
        actor.Character.Spells.SetMemorized(1, spell);
        actor.CanCast = true;
        var target = CreateCombatant(
            2,
            new(3, 1),
            CombatSide.Player);
        return (CreateSession(actor, target), actor);
    }

    private sealed class FixedRandom(int value) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(value, minimumInclusive, maximumInclusive);
    }

    private sealed class CountingRandom(int value) : IRandom
    {
        public List<(int Minimum, int Maximum)> Draws { get; } = [];

        public int Next(int minimumInclusive, int maximumInclusive)
        {
            Draws.Add((minimumInclusive, maximumInclusive));
            return Math.Clamp(value, minimumInclusive, maximumInclusive);
        }
    }
}
