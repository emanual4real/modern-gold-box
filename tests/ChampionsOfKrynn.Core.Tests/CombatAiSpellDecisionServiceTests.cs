using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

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
            new(SpellKind.ProtectionFromEvil),
            1));
        Assert.False(service.Decide(
            session,
            caster,
            new(SpellKind.Fireball),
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
            .Decide(session, caster, new(SpellKind.CureLightWounds), 0));
        ally.Character.CurrentHitPoints =
            ally.Character.MaximumHitPoints;
        Assert.False(new CombatAiSpellDecisionService(
            new FixedRandom(20))
            .Decide(session, caster, new(SpellKind.CureLightWounds), 0));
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

        var target = CombatAiSpellDecisionService.FindCureTarget(session, caster);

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
            CombatAiSpellDecisionService.FindCureTarget(session, caster));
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
            new(SpellKind.Fireball),
            7));
    }

    [Theory]
    // combatai.pas:171-191 DecideCastSpell for 66 Cause Serious Wounds
    // (gdconsts.pas:801-803: aiPriority 3, offensive 1, aiRadius 0, range
    // base 0, area 4). magic.pas:802: range 0 with area 4 becomes 1, so
    // CountTargets(character, 1) needs an enemy beside the caster.
    [InlineData(2, 3, true)]
    [InlineData(3, 3, false)]
    [InlineData(2, 4, false)]
    public void CauseSeriousWoundsNeedsAnAdjacentEnemyAtPriorityThree(
        int enemyX,
        int minimumPriority,
        bool expected)
    {
        var caster = Combatant(1, CombatSide.Enemy, new(1, 1));
        var enemy = Combatant(2, CombatSide.Player, new(enemyX, 1));
        var session = Session(caster, enemy);

        Assert.Equal(
            expected,
            new CombatAiSpellDecisionService(new FixedRandom(20))
                .Decide(session, caster, new(SpellKind.CauseSeriousWounds), minimumPriority));
    }

    [Theory]
    // charhlp.pas:1389-1390: CountTargets builds the list with
    // GetIconSize(character). gdconsts.pas:555-559 iconDelta: size 2 adds
    // the cell below, size 3 the cell to the right and size 4 both and the
    // corner. From (1, 1), only sizes 3 and 4 reach (2, 1), beside an
    // enemy at (3, 1) for range 1.
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(3, true)]
    [InlineData(4, true)]
    public void CountTargetsMeasuresFromTheWholeCasterIcon(
        byte iconSize,
        bool expected)
    {
        var caster = Combatant(1, CombatSide.Enemy, new(1, 1));
        caster.Character.Appearance = new() { IconDimensions = iconSize };
        var enemy = Combatant(2, CombatSide.Player, new(3, 1));
        var session = Session(caster, enemy);

        Assert.Equal(
            expected,
            new CombatAiSpellDecisionService(new FixedRandom(20))
                .Decide(session, caster, new(SpellKind.CauseSeriousWounds), 3));
    }

    [Theory]
    // combatai.pas:171-191 DecideCastSpell for 70 Sticks to Snakes
    // (gdconsts.pas:813-815: aiPriority 4, offensive 1, aiRadius 0, range
    // base 3, range per level 0). magic.pas:799: CalcSpellRange is 3, so
    // CountTargets(character, 3) needs an enemy within three cells; with
    // aiRadius 0 no area save is rolled.
    [InlineData(4, 4, true)]
    [InlineData(4, 1, true)]
    [InlineData(5, 4, false)]
    [InlineData(4, 5, false)]
    public void SticksToSnakesNeedsAnEnemyWithinThreeAtPriorityFour(
        int enemyX,
        int minimumPriority,
        bool expected)
    {
        var caster = Combatant(1, CombatSide.Enemy, new(1, 1));
        var enemy = Combatant(2, CombatSide.Player, new(enemyX, 1));
        var session = Session(caster, enemy);

        Assert.Equal(
            expected,
            new CombatAiSpellDecisionService(new FixedRandom(20))
                .Decide(session, caster, new(SpellKind.SticksToSnakes), minimumPriority));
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
