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

    [Theory]
    // cbtacts.pas:1039-1042: a body beside the caster is preferred unless
    // the most wounded creature found is below 8 hit points.
    [InlineData(8, CreatureStatus.Dying, true)]
    [InlineData(7, CreatureStatus.Dying, false)]
    [InlineData(9, CreatureStatus.Unconscious, true)]
    // Lines 1033-1034: dead bodies are passed over.
    [InlineData(8, CreatureStatus.Dead, false)]
    public void CureLightWoundsWeighsAnAdjacentBodyAgainstTheWounded(
        int allyHitPoints,
        CreatureStatus bodyStatus,
        bool picksBody)
    {
        var caster = Combatant(1, CombatSide.Player, new(1, 1));
        var ally = Combatant(2, CombatSide.Player, new(2, 1));
        var fallen = Combatant(3, CombatSide.Player, new(1, 2));
        ally.Character.CurrentHitPoints = (byte)allyHitPoints;
        fallen.Character.CurrentHitPoints = 0;
        fallen.Character.Status = bodyStatus;
        fallen.Character.InPlay = false;
        var session = Session(caster, ally, fallen);
        session.RecordStartingBodies();

        var target = new CombatAiSpellDecisionService(
            new FixedRandom(20))
            .SelectTarget(session, caster, new(3));

        Assert.Same(picksBody ? fallen : ally, target);
    }

    [Fact]
    public void CureLightWoundsPrefersTheCasterBelowHalf()
    {
        // cbtacts.pas:1024-1028: the scan ends on the caster's own cell
        // (direction 8), which wins below half its maximum even when an
        // ally has fewer hit points.
        var caster = Combatant(1, CombatSide.Player, new(1, 1));
        var ally = Combatant(2, CombatSide.Player, new(2, 1));
        caster.Character.CurrentHitPoints = 4;
        ally.Character.CurrentHitPoints = 2;
        var session = Session(caster, ally);

        Assert.Same(
            caster,
            new CombatAiSpellDecisionService(new FixedRandom(20))
                .SelectTarget(session, caster, new(3)));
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
