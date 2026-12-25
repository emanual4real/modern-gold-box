using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class SpellCureWoundsTests
{
    [Theory]
    // magic.pas:1199-1210 SpellCureLightWounds: 1d8, and a 1d8 bonus
    // rolled first when the caster's deity is 4.
    [InlineData(3, 0, new[] { 5 }, 5)]
    [InlineData(3, 4, new[] { 3, 5 }, 8)]
    [InlineData(3, 3, new[] { 5 }, 5)]
    // magic.pas:1939-1949 SpellCureSeriousWounds: 2d8 + 1 and the same
    // bonus.
    [InlineData(58, 0, new[] { 4, 6 }, 11)]
    [InlineData(58, 4, new[] { 2, 4, 6 }, 13)]
    public void CureHealsADownedBodyWithoutReturningItToPlay(
        int spell,
        sbyte deity,
        int[] rolls,
        int expectedHealing)
    {
        var (session, caster, fallen) = CreateEncounter(deity);
        var outcome = Cast(session, caster, fallen, SpellId.FromChampions((byte)spell));

        var result = new CombatSpellEffectDispatcher(
            SourceCombatSpellCatalog.Create(),
            new SequenceRandom(rolls))
            .Dispatch(session, outcome);

        // fxengine.pas:1058-1082 RestoreHitPoints: a dying creature out
        // of play becomes unconscious and stays out of play in combat.
        Assert.Equal(expectedHealing, result.AmountApplied);
        Assert.Equal(
            expectedHealing,
            fallen.Character.CurrentHitPoints);
        Assert.Equal(
            CreatureStatus.Unconscious,
            fallen.Character.Status);
        Assert.False(fallen.IsInPlay);
        // charhlp.pas:1341-1352 AnnounceHealStatus.
        Assert.Contains(
            result.PresentationEvents!,
            presentation =>
                presentation.Text ==
                    "Fallen is partially healed" &&
                !presentation.EffectAnimation);
    }

    [Fact]
    public void CureAnnouncesAFullHeal()
    {
        var (session, caster, fallen) = CreateEncounter(0);
        fallen.Character.CurrentHitPoints = 15;

        var result = new CombatSpellEffectDispatcher(
            SourceCombatSpellCatalog.Create(),
            new SequenceRandom(8))
            .Dispatch(
                session,
                Cast(session, caster, fallen, new(SpellKind.CureLightWounds)));

        Assert.Equal(20, fallen.Character.CurrentHitPoints);
        Assert.Contains(
            result.PresentationEvents!,
            presentation =>
                presentation.Text == "Fallen is fully healed");
    }

    [Fact]
    public void CureCriticalWoundsIsSpentToNoEffect()
    {
        // SOURCE DEFECT: magic.pas:2052-2057 SpellCureCriticalWounds has
        // an empty body.
        var (session, caster, fallen) = CreateEncounter(0);
        caster.Character.Progression.SetClassLevel(
            (int)CharacterClass.Cleric,
            9);

        var result = new CombatSpellEffectDispatcher(
            SourceCombatSpellCatalog.Create(),
            new SequenceRandom(8, 8, 8))
            .Dispatch(
                session,
                Cast(session, caster, fallen, new(SpellKind.CureCriticalWounds)));

        Assert.Equal(0, result.AmountApplied);
        Assert.Equal(0, fallen.Character.CurrentHitPoints);
        Assert.Equal(
            CreatureStatus.Dying,
            fallen.Character.Status);
    }

    private static CombatSpellCastOutcome Cast(
        CombatSession session,
        CombatantState caster,
        CombatantState target,
        SpellId spell)
    {
        caster.Character.Spells.SetMemorized(0, spell);
        while (!ReferenceEquals(session.Current, caster))
        {
            Assert.True(session.AdvanceTurn());
        }
        var command = new CombatSpellCommand(
            SourceCombatSpellCatalog.Create(),
            new FixedRandom(1));
        var begun = command.Begin(session, caster, target, spell);
        Assert.True(begun.Delayed);
        while (!ReferenceEquals(session.Current, caster))
        {
            Assert.True(session.AdvanceTurn());
        }
        return command.Complete(session, caster, target);
    }

    private static (
        CombatSession Session,
        CombatantState Caster,
        CombatantState Fallen) CreateEncounter(sbyte deity)
    {
        var caster = Combatant(1, "Cleric", new(1, 1));
        caster.Character.Identity.Deity = deity;
        var fallen = Combatant(2, "Fallen", new(2, 1));
        fallen.Character.CurrentHitPoints = 0;
        fallen.Character.Status = CreatureStatus.Dying;
        fallen.Character.InPlay = false;
        var enemy = Combatant(
            3,
            "Enemy",
            new(20, 1),
            CombatSide.Enemy);
        var session = new CombatSession(
            [caster, fallen, enemy],
            new FixedRandom(1),
            arenaMap: new OpenArena());
        // combatst.pas:776-787: the fallen member is placed as a body.
        session.RecordStartingBodies();
        session.Start();
        session.BeginRound();
        return (session, caster, fallen);
    }

    private static CombatantState Combatant(
        int id,
        string name,
        CombatPosition position,
        CombatSide side = CombatSide.Player)
    {
        var character = new Character(
            new CharacterIdentity(
                new(id),
                name,
                Race.Human,
                CharacterClass.Cleric,
                0,
                0),
            new(),
            new())
        {
            CurrentHitPoints = 20,
            MaximumHitPoints = 20,
        };
        character.Abilities[Ability.Wisdom] = new(9, 9);
        character.Progression.SetClassLevel(
            (int)CharacterClass.Cleric,
            1);
        return new(
            character,
            side,
            position,
            side == CombatSide.Player);
    }

    private sealed class FixedRandom(int value) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(value, minimumInclusive, maximumInclusive);
    }

    private sealed class SequenceRandom(params int[] values) : IRandom
    {
        private int index;

        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(
                values[index++],
                minimumInclusive,
                maximumInclusive);
    }

    private sealed class OpenArena : ICombatArenaMap
    {
        public int? GetMovementCost(CombatPosition position) => 1;
        public int GetBlockingLevel(CombatPosition position) => 0;
        public int GetClearance(CombatPosition position) => 1;
        public bool IsStinkingCloud(CombatPosition position) => false;
    }
}
