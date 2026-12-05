using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CombatAiSpellDecisionServiceTests
{
    [Fact]
    public void BuffQualifiesAtMinimumPriorityButOffensiveSpellNeedsTarget()
    {
        var caster = Combatant(
            1,
            CombatSide.Player,
            new(1, 1));
        var session = Session(caster);
        var service = new CombatAiSpellDecisionService(
            new FixedRandom(20));

        Assert.True(service.Decide(
            session,
            caster,
            new(6),
            1));
        Assert.False(service.Decide(
            session,
            caster,
            new(47),
            7));
    }

    [Fact]
    public void CureLightWoundsRequiresWoundedAdjacentAlly()
    {
        var caster = Combatant(
            1,
            CombatSide.Player,
            new(1, 1));
        var ally = Combatant(
            2,
            CombatSide.Player,
            new(2, 1));
        ally.Character.CurrentHitPoints = 4;
        var session = Session(caster, ally);

        Assert.True(new CombatAiSpellDecisionService(
            new FixedRandom(20))
            .Decide(session, caster, new(3), 0));
        ally.Character.CurrentHitPoints =
            ally.Character.MaximumHitPoints;
        Assert.False(new CombatAiSpellDecisionService(
            new FixedRandom(20))
            .Decide(session, caster, new(3), 0));
    }

    [Fact]
    public void AreaSpellRejectsFriendlyFailedSave()
    {
        var caster = Combatant(
            1,
            CombatSide.Player,
            new(1, 1));
        var enemy = Combatant(
            2,
            CombatSide.Enemy,
            new(3, 1));
        var ally = Combatant(
            3,
            CombatSide.Player,
            new(3, 2));
        var session = Session(caster, enemy, ally);
        var spell = new CombatAiSpellDecisionService(
            new FixedRandom(1));

        Assert.False(spell.Decide(
            session,
            caster,
            new(47),
            7));
    }

    private static CombatSession Session(
        params CombatantState[] combatants) =>
        new(combatants, new FixedRandom(1));

    private static CombatantState Combatant(
        int id,
        CombatSide side,
        CombatPosition position) =>
        new(
            new Character(
                new CharacterIdentity(
                    new(id),
                    $"Target {id}",
                    Race.Human,
                    CharacterClass.Fighter,
                    0,
                    0),
                new(),
                new())
            {
                CurrentHitPoints = 10,
                MaximumHitPoints = 10,
                Progression = new()
                {
                    MovementBase = 12,
                },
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
