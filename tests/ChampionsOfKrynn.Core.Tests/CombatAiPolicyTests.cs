using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CombatAiPolicyTests
{
    [Fact]
    public void SelectsMeleeAgainstNearestAdjacentEnemy()
    {
        var actor = CreateCombatant(1, new(1, 1), CombatSide.Player);
        var near = CreateCombatant(2, new(2, 1), CombatSide.Enemy);
        var far = CreateCombatant(3, new(5, 5), CombatSide.Enemy);
        var session = CreateSession(actor, near, far);

        var decision = new CombatAiPolicy().Decide(
            session,
            actor,
            hostileHitPointPercent: 100,
            hostileMoraleBase: 100);

        Assert.Equal(CombatAiIntent.MeleeAttack, decision.Intent);
        Assert.Equal(near.Character.Identity.Id, decision.Target);
    }

    [Fact]
    public void FleeingStateOverridesNormalIntent()
    {
        var actor = CreateCombatant(1, new(1, 1), CombatSide.Player);
        actor.Fleeing = true;
        var session = CreateSession(actor);

        var decision = new CombatAiPolicy().Decide(session, actor, 100, 100);

        Assert.Equal(CombatAiIntent.Flee, decision.Intent);
    }

    [Fact]
    public void HelplessCreatureDoesNothing()
    {
        var actor = CreateCombatant(1, new(1, 1), CombatSide.Player);
        actor.Character.AddEffect(new(KnownEffectIds.Helpless, 0, 1, 0));
        var session = CreateSession(actor);

        var decision = new CombatAiPolicy().Decide(session, actor, 100, 100);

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
            100,
            availableSpell: new(15));

        Assert.Equal(CombatAiIntent.CastSpell, decision.Intent);
        Assert.Equal(new SpellId(15), decision.Spell);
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
        CombatSide side) =>
        new(
            new Character(
                new CharacterIdentity(
                    new(id),
                    $"Combatant {id}",
                    Race.Human,
                    CharacterClass.Fighter,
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

    private sealed class FixedRandom(int value) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(value, minimumInclusive, maximumInclusive);
    }
}
